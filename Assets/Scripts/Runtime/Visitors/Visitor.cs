using UnityEngine;

public class Visitor : MonoBehaviour
{
    [SerializeField] private Animator _animator;

    private readonly int r_walkingAnimatorHash = Animator.StringToHash("Walk");

    public void SetVisitorsPath()
    {

    }

    private void StartBehaviour()
    {

    }

    private void SetIsIdle() => _animator.SetBool(r_walkingAnimatorHash, false);

    private void SetIsWalking() => _animator.SetBool(r_walkingAnimatorHash, true);
}
