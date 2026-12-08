using UnityEngine;
using static AnimatorHandler;

public class AnimationController : MonoBehaviour
{
    [SerializeField]
    private Animator myAnimator = null;
    [SerializeField]
    private AnimatorHandler myAnimatorHandler = null;

    public bool getIKActiveRightArm()
    {
        return myAnimatorHandler.getIKActiveRightArm();
    }

    public void setIKActive(bool value)
    {
        myAnimatorHandler.setIKActive(value);
    }

    public void setIKHead(bool value)
    {
        myAnimatorHandler.setIKHead(value);
    }

    public void setIKRightArm(bool value)
    {
        myAnimatorHandler.setIKRightArm(value);
    }

    public void setIKLeftArm(bool value)
    {
        myAnimatorHandler.setIKLeftArm(value);
    }

    public void setRightArmIKTransform(Transform transform, Vector3 rightHandAdjustment)
    {
        myAnimatorHandler.setRightArmIKTransform(transform, rightHandAdjustment);
    }

    public void flipRightArmIKRotation(bool flip)
    {
        myAnimatorHandler.flipRightArmIKRotation(flip);
    }

    public void setLeftArmIKTransform(Transform transform)
    {
        myAnimatorHandler.setLeftArmIKTransform(transform);
    }

    public void setCharacterPosition(Vector3 pos)
    {
        myAnimator.transform.localPosition = pos;
    }

    public void setAnimatorLayerWeight(int layer, float weight)
    {
        myAnimator.SetLayerWeight(layer, weight);
    }

    public void setAnimatorLayerWeight(string layerName, float weight)
    {
        myAnimator.SetLayerWeight(myAnimator.GetLayerIndex(layerName), weight);
    }

    public void setHandPose(float pose)
    {
        //myAnimator[layerName].speed = 0;
        myAnimator.SetFloat("HandAnimSpeed", 0);
        myAnimator.SetFloat("HandPose", pose);
    }

    public void setLerpSpeed(float speed)
    {
        myAnimatorHandler.setLerpSpeed(speed);
    }

    public void resetLerpSpeed()
    {
        myAnimatorHandler.resetLerpSpeed();
    }

    public void setAnimatorBool(string name, bool value)
    {
        myAnimator.SetBool(name, value);
    }

    public void setAnimatorFloat(string name, float value)
    {
        myAnimator.SetFloat(name, value);
    }

    public void setAnimatorInteger(string name, int value)
    {
        myAnimator.SetInteger(name, value);
    }

    public void setHandInteractionType(HandInteractionType handInteractionType)
    {
        myAnimator.SetInteger("HandInteractionType", (int)handInteractionType);
    }

    public void setPlayerRotationLock(bool value)
    {
        GetComponent<CameraMove>().parentRotationLock = value;
    }

    public void setPlayerForwardRotation()
    {
        transform.localRotation = Quaternion.identity;
    }

    public void setPlayerForwardRotation(Quaternion direction)
    {
        transform.localRotation = direction;
    }
}