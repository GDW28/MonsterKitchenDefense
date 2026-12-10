using MonsterKitchen.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace MonsterKitchen.Animation
{
    /// <summary>
    /// 한 장짜리 그림을 촘촘한 격자 메시에 입혀 발·팔·몸통을 따로 휘게 한다(프레임 그림이 필요 없다).
    /// 그림, 좌우 반전, 색(맞았을 때 깜박임), 정렬 순서는 원래 SpriteRenderer를 그대로 따르고, 원래 렌더러는 그리지 않는다.
    /// 텍스처를 복사하지 않으며, 상점·도움말 같은 UI는 원래 그림을 그대로 쓴다.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class SpriteMotionRig : MonoBehaviour
    {
        const int Columns = 24;
        const int Rows = 28;
        static readonly int MainTex = Shader.PropertyToID("_MainTex");
        static readonly int Tint = Shader.PropertyToID("_Color");

        SpriteRenderer m_Source;
        Sprite m_Sprite;
        Mesh m_Mesh;
        MeshRenderer m_Renderer;
        GameObject m_Visual;
        MaterialPropertyBlock m_Properties;
        Vector3[] m_Base;
        Vector3[] m_Vertices;
        /// <summary>꼭짓점마다 (왼발, 오른발, 왼팔, 오른팔)에 붙은 정도</summary>
        Vector4[] m_Weights;
        /// <summary>꼭짓점마다 몸통에 붙은 정도(발바닥 쪽은 0 → 땅에 붙은 채로 몸만 움직인다)</summary>
        float[] m_Body;
        float m_Height;
        bool m_PreviousForceOff;

        public Mesh AnimatedMesh => m_Mesh;
        public Sprite SourceSprite => m_Sprite;

        /// <summary>source에 붙여 돌려준다(이미 있으면 그것). 재질(Resources/CharacterMotion)이 없으면 원래 그림을 그대로 보여 준다.</summary>
        public static SpriteMotionRig Attach(SpriteRenderer source)
        {
            if (source == null)
                return null;
            var rig = source.GetComponent<SpriteMotionRig>();
            if (rig == null)
                rig = source.gameObject.AddComponent<SpriteMotionRig>();
            rig.Bind(source);
            return rig;
        }

        void Bind(SpriteRenderer source)
        {
            if (m_Source != null)
                return;
            var material = Resources.Load<Material>("CharacterMotion");
            if (material == null)
                return;
            m_Source = source;
            m_PreviousForceOff = source.forceRenderingOff;
            m_Visual = new GameObject("AnimatedSprite");
            m_Visual.transform.SetParent(source.transform, false);
            m_Renderer = m_Visual.AddComponent<MeshRenderer>();
            m_Renderer.sharedMaterial = material;
            m_Renderer.shadowCastingMode = ShadowCastingMode.Off;
            m_Renderer.receiveShadows = false;
            m_Mesh = new Mesh { name = "Character motion grid" };
            m_Mesh.MarkDynamic();
            m_Visual.AddComponent<MeshFilter>().sharedMesh = m_Mesh;
            m_Properties = new MaterialPropertyBlock();
            source.forceRenderingOff = true;
        }

        static float Smooth(float from, float to, float value) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));

        /// <summary>center에서 1이고 width만큼 멀어질수록 줄어드는 종 모양 값</summary>
        static float Bell(float value, float center, float width)
        {
            float v = (value - center) / width;
            return Mathf.Exp(-v * v * 2f);
        }

        /// <summary>그림 전체(캔버스)를 덮는 격자를 만들고, 꼭짓점마다 발·팔·몸통 가중치를 정한다.</summary>
        void Build(Sprite sprite)
        {
            m_Sprite = sprite;
            m_Mesh.Clear();
            if (sprite == null)
                return;
            Rect rect = sprite.rect;
            Vector2 pivot = sprite.pivot / rect.size;
            float width = rect.width / sprite.pixelsPerUnit;
            m_Height = rect.height / sprite.pixelsPerUnit;
            int count = (Columns + 1) * (Rows + 1);
            m_Base = new Vector3[count];
            m_Vertices = new Vector3[count];
            m_Weights = new Vector4[count];
            m_Body = new float[count];
            var uv = new Vector2[count];
            var indices = new int[Columns * Rows * 6];
            // 아틀라스에 묶이지 않은 그림도 textureRect는 투명 여백을 잘라 낼 수 있다.
            // 격자는 캔버스 전체를 덮으므로 UV도 캔버스 전체(rect)를 써야 그림이 늘어나지 않는다.
            Rect textureRect = sprite.packed ? sprite.textureRect : sprite.rect;
            for (int y = 0; y <= Rows; y++)
            {
                for (int x = 0; x <= Columns; x++)
                {
                    int i = y * (Columns + 1) + x;
                    float u = x / (float)Columns;
                    float v = y / (float)Rows;
                    m_Base[i] = new Vector3((u - pivot.x) * width, (v - pivot.y) * m_Height, 0f);
                    uv[i] = new Vector2((textureRect.x + u * textureRect.width) / sprite.texture.width,
                        (textureRect.y + v * textureRect.height) / sprite.texture.height);
                    // 발은 기준점(발바닥) 바로 위의 띠, 팔은 그 위 몸 양옆. 왼쪽/오른쪽은 캔버스 가로 위치로 나눈다.
                    float feet = (1f - Smooth(pivot.y + 0.14f, pivot.y + 0.27f, v)) * Smooth(pivot.y - 0.025f, pivot.y + 0.015f, v);
                    float arm = Bell(v, pivot.y + 0.31f, 0.19f);
                    m_Weights[i] = new Vector4(Bell(u, 0.37f, 0.14f) * feet, Bell(u, 0.65f, 0.14f) * feet,
                        Bell(u, 0.24f, 0.17f) * arm, Bell(u, 0.78f, 0.17f) * arm);
                    m_Body[i] = Smooth(pivot.y + 0.025f, pivot.y + 0.23f, v);
                }
            }
            int index = 0;
            for (int y = 0; y < Rows; y++)
            {
                for (int x = 0; x < Columns; x++)
                {
                    int a = y * (Columns + 1) + x;
                    int b = a + 1;
                    int c = a + Columns + 1;
                    int d = c + 1;
                    indices[index++] = a;
                    indices[index++] = c;
                    indices[index++] = b;
                    indices[index++] = b;
                    indices[index++] = c;
                    indices[index++] = d;
                }
            }
            m_Mesh.vertices = m_Base;
            m_Mesh.uv = uv;
            m_Mesh.triangles = indices;
            m_Mesh.RecalculateBounds();
        }

        /// <summary>pose대로 꼭짓점을 옮긴다. 매 프레임 부른다(자세가 쌓이지 않고 항상 처음 모양에서 계산한다).</summary>
        public void RenderPose(CharacterPose pose)
        {
            if (m_Source == null)
                Bind(GetComponent<SpriteRenderer>());
            if (m_Source == null || m_Renderer == null)
                return;
            if (m_Source.sprite != m_Sprite)
                Build(m_Source.sprite);
            m_Renderer.enabled = m_Source.enabled && m_Sprite != null;
            if (m_Sprite == null)
                return;
            m_Source.forceRenderingOff = true;

            // 공격할 때 몸 전체가 공격 방향으로 나갔다가(Strike) 돌아온다. 힘을 모을 때(Windup)는 살짝 물러난다.
            float attack = pose.Strike * 0.085f - pose.Windup * 0.035f - pose.Recover * 0.012f;
            for (int i = 0; i < m_Base.Length; i++)
            {
                Vector3 p = m_Base[i];
                Vector4 w = m_Weights[i];
                float body = m_Body[i];
                // 정면·뒷면에서는 발을 화면 가로로 벌리지 않고 깊이 방향으로 내딛는다.
                Vector2 step = pose.StepAxis * (w.x * pose.LeftStep + w.y * pose.RightStep);
                p.x += m_Height * step.x;
                p.y += m_Height * step.y;
                p.y += m_Height * (w.x * pose.LeftLift + w.y * pose.RightLift);
                // 팔(왼팔과 오른팔이 반대로)
                Vector2 arms = pose.ArmAxis * ((w.z - w.w) * pose.ArmSwing);
                p.x += m_Height * arms.x;
                p.y += m_Height * arms.y;
                // 몸통: 흔들림, 기울기(위로 갈수록 더), 숨쉬기·눌림
                p.x += m_Height * pose.BodyX * body + p.y * pose.Lean * body;
                p.y += m_Height * pose.BodyY * body + p.y * (pose.Breath - pose.Squash) * body;
                p.x += p.x * pose.Squash * body;
                p.x += pose.Aim.x * attack * m_Height * body;
                p.y += pose.Aim.y * attack * m_Height * body * 0.5f;

                float hands = w.z + w.w;
                switch (pose.Element)
                {
                    case Element.Fire:
                        // 주먹을 공격 방향으로 내지른다.
                        p.x += pose.Aim.x * (pose.Strike * 0.1f - pose.Windup * 0.035f) * m_Height * hands;
                        p.y += (pose.Windup * 0.035f + pose.Strike * 0.025f) * m_Height * hands;
                        break;
                    case Element.Water:
                        // 두 팔을 모았다가 양옆으로 벌린다.
                        p.x += (w.w - w.z) * (pose.Strike * 0.065f - pose.Windup * 0.025f) * m_Height;
                        p.y += (pose.Windup * 0.045f - pose.Strike * 0.035f) * m_Height * hands;
                        break;
                    case Element.Grass:
                        // 팔을 들어 올리며 씨앗을 쏜다.
                        p.y += (pose.Strike * 0.095f - pose.Windup * 0.025f) * m_Height * hands;
                        p.x += pose.Aim.x * pose.Strike * 0.055f * m_Height * hands;
                        break;
                }
                if (m_Source.flipX)
                    p.x = -p.x;
                if (m_Source.flipY)
                    p.y = -p.y;
                m_Vertices[i] = p;
            }
            m_Mesh.vertices = m_Vertices;
            m_Mesh.RecalculateBounds();

            m_Renderer.sortingLayerID = m_Source.sortingLayerID;
            m_Renderer.sortingOrder = m_Source.sortingOrder;
            m_Properties.SetTexture(MainTex, m_Sprite.texture);
            m_Properties.SetColor(Tint, m_Source.color);
            m_Renderer.SetPropertyBlock(m_Properties);
        }

        void OnDisable()
        {
            if (m_Source != null)
                m_Source.forceRenderingOff = m_PreviousForceOff;
            if (m_Renderer != null)
                m_Renderer.enabled = false;
        }

        void OnDestroy()
        {
            if (m_Source != null)
                m_Source.forceRenderingOff = m_PreviousForceOff;
            DestroyOwned(m_Mesh);
            DestroyOwned(m_Visual);
        }

        static void DestroyOwned(Object target)
        {
            if (target == null)
                return;
            if (Application.isPlaying)
                Destroy(target);
            else
                DestroyImmediate(target);
        }
    }
}
