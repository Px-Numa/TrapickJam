using UnityEngine;

public class DynamiteFireballVisual : MonoBehaviour
{
    [SerializeField] private GameObject _firstfireball;
    [SerializeField] private GameObject[] _secondfireballs;

    private void SetActive(GameObject fireball, bool isActive)
    {
        if (fireball != null) fireball.SetActive(isActive);
    }

    public void InitFireballsFromAnimationEvent()
    {
        SetActive(_firstfireball, true);

        foreach (GameObject fireball in _secondfireballs)
        {
            SetActive(fireball, false);
        }
    }

    public void SwitchFireballsFromAnimationEvent()
    {
        SetActive(_firstfireball, false);

        foreach (GameObject fireball in _secondfireballs)
        {
            SetActive(fireball, true);
        }
    }

    public void FinishFireballsFromAnimationEvent()
    {
        foreach (GameObject fireball in _secondfireballs)
        {
            SetActive(fireball, false);
        }
    }
}
