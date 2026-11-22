using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Material inspector for Terrain Shadergraph.
/// Adds hover tooltips (like MonoBehaviour [Tooltip]) since Shader Graph has no built-in property comments in Unity 2022.3.
/// </summary>
public class TerrainShaderGraphGUI : ShaderGUI
{
    static readonly Dictionary<string, string> Tooltips = new Dictionary<string, string>
    {
        // Global
        { "_Blend_Texture_Layers", "开启后：近景与远景贴图用 Overlay 混合；关闭后：按相机距离在两者间过渡。" },
        { "_Fade_Distance", "近景↔远景过渡的相机距离阈值（仅在未勾选 Blend Texture Layers 时生效）。" },
        { "_Detail_Antitiling", "近景贴图开启 Stochastic 抗重复平铺。" },
        { "_Distance_Antitiling", "远景贴图开启 Stochastic 抗重复平铺。" },
        { "_Turn_On_Normals", "根据贴图亮度自动生成法线（效果偏 hack，可按需开关）。" },
        { "_Ground_Texture_Noise", "用噪声在地面层与山体层之间做局部混杂，数值越大变化越明显。" },

        // Height thresholds (relative to terrain max height)
        { "_Sea_Height", "海水/最低层高度上限。纹理高度相对地形最大高度，例如地形高 600 则阈值也应低于 600。" },
        { "_Shore_Height", "岸边层高度上限（高于 Sea，低于 Ground）。" },
        { "_Ground_Height", "地面层高度上限（高于 Shore，低于 Mountain）。" },
        { "_Mountain_Height", "山体层高度上限；再往上过渡到 Peak（峰顶）。悬崖由坡度单独控制。" },

        // Shore / Sea
        { "_Shore_Texture_Detail", "岸边近景贴图（近距离平铺）。" },
        { "_Shore_Texture_Distance", "岸边远景贴图（远距离覆盖更大范围）。" },
        { "_Shore_Color_Detail", "岸边近景颜色叠加。" },
        { "_Shore_Color_Distance", "岸边远景颜色叠加。" },
        { "_Shore_Scale_Detail", "岸边近景平铺次数；越大贴图越密（如 2000 表示横向约平铺 2000 次）。" },
        { "_Shore_Scale_Distance", "岸边远景缩放；约 1 表示拉满整块地形。" },
        { "_Shore_Normal_Detail", "岸边近景法线强度，常见约 1–5。" },
        { "_Shore_Normal_Distance", "岸边远景法线强度，通常需远大于近景（约 2000–3000）。" },
        { "_Shore_Smoothness_Detail", "岸边近景光滑度。" },
        { "_Shore_Smoothness_Distance", "岸边远景光滑度。" },
        { "_Shore_Metallic_Detail", "岸边近景金属度。" },
        { "_Shore_Metallic_Distance", "岸边远景金属度。" },

        // Ground
        { "_Ground_Texture_Detail", "地面近景贴图。" },
        { "_Ground_Texture_Distance", "地面远景贴图。" },
        { "_Ground_Color_Detail", "地面近景颜色叠加。" },
        { "_Ground_Color_Distance", "地面远景颜色叠加。" },
        { "_Ground_Scale_Detail", "地面近景平铺次数；越大越密。" },
        { "_Ground_Scale_Distance", "地面远景缩放；约 1 表示覆盖整块地形。" },
        { "_Ground_Normal_Detail", "地面近景法线强度，常见约 1–5。" },
        { "_Ground_Normal_Distance", "地面远景法线强度，通常约 2000–3000。" },
        { "_Ground_Smoothness_Detail", "地面近景光滑度。" },
        { "_Ground_Smoothness_Distance", "地面远景光滑度。" },
        { "_Ground_Metallic_Detail", "地面近景金属度。" },
        { "_Ground_Metallic_Distance", "地面远景金属度。" },

        // Mountain
        { "_Mountain_Texture_Detail", "山体近景贴图。" },
        { "_Mountain_Texture_Distance", "山体远景贴图。" },
        { "_Mountain_Color_Detail", "山体近景颜色叠加。" },
        { "_Mountain_Color_Distance", "山体远景颜色叠加。" },
        { "_Mountain_Scale_Detail", "山体近景平铺次数；越大越密。" },
        { "_Mountain_Scale_Distance", "山体远景缩放；约 1 表示覆盖整块地形。" },
        { "_Mountain_Normal_Detail", "山体近景法线强度，常见约 1–5。" },
        { "_Mountain_Normal_Distance", "山体远景法线强度，通常约 2000–3000。" },
        { "_Mountain_Smoothness_Detail", "山体近景光滑度。" },
        { "_Mountain_Smoothness_Distance", "山体远景光滑度。" },
        { "_Mountain_Metallic_Detail", "山体近景金属度。" },
        { "_Mountain_Metallic_Distance", "山体远景金属度。" },

        // Peak
        { "_Peak_Texture_Detail", "峰顶近景贴图。" },
        { "_Peak_Texture_Distance", "峰顶远景贴图。" },
        { "_Peak_Color_Detail", "峰顶近景颜色叠加。" },
        { "_Peak_Color_Distance", "峰顶远景颜色叠加。" },
        { "_Peak_Scale_Detail", "峰顶近景平铺次数；越大越密。" },
        { "_Peak_Scale_Distance", "峰顶远景缩放；约 1 表示覆盖整块地形。" },
        { "_Peak_Normal_Detail", "峰顶近景法线强度，常见约 1–5。" },
        { "_Peak_Normal_Distance", "峰顶远景法线强度，通常约 2000–3000。" },
        { "_Peak_Smoothness_Detail", "峰顶近景光滑度。" },
        { "_Peak_Smoothness_Distance", "峰顶远景光滑度。" },
        { "_Peak_Metallic_Detail", "峰顶近景金属度。" },
        { "_Peak_Metallic_Distance", "峰顶远景金属度。" },

        // Cliff (angle-based, triplanar — scale inverted)
        { "_Cliff_Texture_Detail", "悬崖近景贴图（按坡度显示，Tri-Planar 投影）。" },
        { "_Cliff_Texture_Distance", "悬崖远景贴图（按坡度显示，Tri-Planar 投影）。" },
        { "_Cliff_Color_Detail", "悬崖近景颜色叠加。" },
        { "_Cliff_Color_Distance", "悬崖远景颜色叠加。" },
        { "_Cliff_Scale_Detail", "悬崖近景缩放。因 Tri-Planar，缩放与高度层相反，常用约 0.005–0.1。" },
        { "_Cliff_Scale_Distance", "悬崖远景缩放。因 Tri-Planar，常用约 0.005–0.1。" },
        { "_Cliff_Normal_Detail", "悬崖近景法线强度。" },
        { "_Cliff_Normal_Distance", "悬崖远景法线强度。" },
        { "_Cliff_Smoothness_Detail", "悬崖近景光滑度。" },
        { "_Cliff_Smoothness_Distance", "悬崖远景光滑度。" },
        { "_Cliff_Metallic_Detail", "悬崖近景金属度。" },
        { "_Cliff_Metallic_Distance", "悬崖远景金属度。" },
    };

    public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
    {
        EditorGUILayout.HelpBox(
            "程序化地形材质：按高度/坡度自动选层，不使用 Paint Texture。\n" +
            "Detail=近景平铺，Distance=远景。鼠标悬停字段可看简要说明。",
            MessageType.Info);

        foreach (var prop in properties)
        {
            if ((prop.flags & MaterialProperty.PropFlags.HideInInspector) != 0)
                continue;

            Tooltips.TryGetValue(prop.name, out var tip);
            materialEditor.ShaderProperty(prop, new GUIContent(prop.displayName, tip ?? string.Empty));
        }

        EditorGUILayout.Space();
        materialEditor.RenderQueueField();
        materialEditor.EnableInstancingField();
        materialEditor.DoubleSidedGIField();
    }
}
