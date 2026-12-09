using UnityEngine;

/// Все материалы создаются от ассета Resources/BoxingBase.mat (шейдер Standard).
/// Ассет нужен, чтобы Unity не выкинул шейдер из сборки — иначе всё фиолетовое.
public static class Mats
{
    static Material template;

    public static Material New(Color c)
    {
        if (template == null)
        {
            template = Resources.Load<Material>("BoxingBase");
            if (template == null)
            {
                var sh = Shader.Find("Standard");
                if (sh == null) sh = Shader.Find("Legacy Shaders/Diffuse");
                template = new Material(sh);
                Debug.LogWarning("BoxingBase.mat не найден — меню «Бокс/Пересоздать сцену» создаст его");
            }
        }
        var m = new Material(template) { color = c };
        m.SetFloat("_Glossiness", 0.25f);
        return m;
    }
}
