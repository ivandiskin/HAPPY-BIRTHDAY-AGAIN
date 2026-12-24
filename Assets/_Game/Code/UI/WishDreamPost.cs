using UnityEngine;
using UnityEngine.UI;

namespace HBA
{
    // The preview is a RenderTexture in a Screen Space Overlay canvas. A single
    // UI shader grades just its image, not the HUD or the gameplay camera, and
    // requires no additional render target, Volume or URP renderer feature.
    sealed class WishDreamPost : MonoBehaviour
    {
        RawImage _image;
        Material _material;
        Material _previous;

        public void Bind(RawImage image)
        {
            _image=image;
            var shader=Resources.Load<Shader>("WishDreamPost");
            if (!_image || !shader || !shader.isSupported) return;
            _previous=_image.material;
            _material=new Material(shader){name="Dream wish image",hideFlags=HideFlags.DontSave};
            _image.material=_material;
        }

        void OnDestroy()
        {
            if (_image && _image.material==_material) _image.material=_previous;
            if (_material) Destroy(_material);
        }
    }
}
