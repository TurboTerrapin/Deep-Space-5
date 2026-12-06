/*
    AnimatorHandler.cs
    - Handles IK positioning
    - Handles animation events (sitting down, getting up)
    Contributor(s): John Aylward
    Last Updated: 12/6/2026
*/

using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Animator))]
public class AnimatorHandler : NetworkBehaviour
{
    //CLASS CONSTANTS
    private static Vector3[] NOT_CAPTAIN_HAND_POSITIONS = new Vector3[] { new Vector3(0.35f, 0.12f, 0.05f), new Vector3(-0.35f, 0.12f, 0.05f) }; // 0 index is right, 1 index is left
    private static Vector3[] CAPTAIN_HAND_POSITIONS = new Vector3[] { new Vector3(0.35f, -0.1f, -1f), new Vector3(-0.35f, -0.1f, -1f) }; // 0 index is right, 1 index is left
    private static Quaternion DEFAULT_HAND_ROTATION = Quaternion.Euler(-20f, 0f, 0f);
    private const float DEFAULT_LERP_SPEED = 5f;
    private const float POSITIONAL_UPDATE_SPEED = 0.1f;
    private const float ROTATIONAL_UPDATE_SPEED = 35f;

    [SerializeField]
    private Animator myAnimator = null;

    public enum HandInteractionType { Grasp, Pinch, Press, SidePinch, None };

    [SerializeField]
    private bool ikActive = true;
    [SerializeField]
    private bool ikHead = true;
    [SerializeField]
    private bool ikRightArm = false;
    [SerializeField]
    private bool ikLeftArm = false;
    [SerializeField]
    private Transform rightHandObj = null;
    [SerializeField]
    private Transform leftHandObj = null;
    [SerializeField]
    private Transform lookObj = null;

    private Vector3[] rightHandPosCurrentAndGoal = new Vector3[2]; // 0 index is current local position, 1 index is goal local position
    private Vector3[] leftHandPosCurrentAndGoal = new Vector3[2]; // 0 index is current local position, 1 index is goal local position
    private Quaternion[] rightHandRotCurrentAndGoal = new Quaternion[2]; // 0 index is current world rotation, 1 index is goal world rotation
    private Quaternion[] leftHandRotCurrentAndGoal = new Quaternion[2]; // 0 index is current world rotation, 1 index is goal world rotation
    private bool shouldAnimLerp = true;
    private float lerpSpeed = 5f;
    private float totalLookAt = 1f;
    private float headLookAt = 1f;
    private float chestLookAt = 0.4f;

    void Start()
    {
        myAnimator = GetComponent<Animator>();
    }

    public bool getIKActiveRightArm()
    {
        return ikRightArm;
    }

    public void setIKActive(bool value)
    {
        ikActive = value;
        if (!IsClient) return;
        if (ikActive == true)
        {
            if (myAnimator.GetBool("IsCaptain"))
            {
                rightHandPosCurrentAndGoal[0] = CAPTAIN_HAND_POSITIONS[0];
                leftHandPosCurrentAndGoal[0] = CAPTAIN_HAND_POSITIONS[1];
            }
            else
            {
                rightHandPosCurrentAndGoal[0] = NOT_CAPTAIN_HAND_POSITIONS[0];
                leftHandPosCurrentAndGoal[0] = NOT_CAPTAIN_HAND_POSITIONS[1];
            }
        }
        //setIKActiveRPC(value);
    }

    public void setIKHead(bool value)
    {
        ikHead = value;
        if (!IsClient) return;
        //setIKHeadRPC(value);
    }

    public void setIKRightArm(bool value)
    {
        ikRightArm = value;
        if (!IsClient) return;
        //setIKRightArmRPC(value);
    }

    public void setIKLeftArm(bool value)
    {
        ikLeftArm = value;
        if (!IsClient) return;
        //setIKLeftArmRPC(value);
    }

    public void setRightArmIKTransform(Transform tr, Vector3 rightHandAdjustment)
    {
        if (tr != null)
        {
            rightHandPosCurrentAndGoal[1] = transform.parent.InverseTransformPoint(tr.position + (transform.parent.rotation * rightHandAdjustment));
            rightHandRotCurrentAndGoal[1] = tr.rotation;
        }
        else
        {
            if (myAnimator.GetBool("IsCaptain"))
            {
                rightHandPosCurrentAndGoal[1] = CAPTAIN_HAND_POSITIONS[0];
            }
            else
            {
                rightHandPosCurrentAndGoal[1] = NOT_CAPTAIN_HAND_POSITIONS[0];
            }
            rightHandRotCurrentAndGoal[1] = transform.parent.rotation * DEFAULT_HAND_ROTATION;
        }
    }

    public void flipRightArmIKRotation(bool flip)
    {
        if (!flip) return;
        rightHandRotCurrentAndGoal[1] = rightHandRotCurrentAndGoal[1] * Quaternion.AngleAxis(180f, Vector3.forward);
    }
    
    public void setLeftArmIKTransform(Transform tr)
    {
        if (tr != null)
        {
            leftHandPosCurrentAndGoal[1] = transform.parent.InverseTransformPoint(tr.position);
            leftHandRotCurrentAndGoal[1] = tr.rotation;
        }
        else
        {
            if (myAnimator.GetBool("IsCaptain"))
            {
                leftHandPosCurrentAndGoal[1] = CAPTAIN_HAND_POSITIONS[1];
            }
            else
            {
                leftHandPosCurrentAndGoal[1] = NOT_CAPTAIN_HAND_POSITIONS[1];
            }
            leftHandRotCurrentAndGoal[1] = transform.parent.rotation * DEFAULT_HAND_ROTATION;
        }
    }

    public void setHandInteractionType(HandInteractionType handInteractionType)
    {
        myAnimator.SetInteger("HandInteractionType", (int)handInteractionType);
    }

    public void setAnimatorLayerWeight(int layer, float weight)
    {
        myAnimator.SetLayerWeight(layer, weight);
    }

    public void setAnimatorLayerWeight(string layerName, float weight)
    {
        myAnimator.SetLayerWeight(myAnimator.GetLayerIndex(layerName), weight);
    }

    public void setLerpSpeed(float speed)
    {
        lerpSpeed = speed;
        if (lerpSpeed < 0)
        {
            shouldAnimLerp = false;
        }
        else
        {
            shouldAnimLerp = true;
        }
    }

    public void resetLerpSpeed()
    {
        lerpSpeed = DEFAULT_LERP_SPEED;
        shouldAnimLerp = true;
    }

    public void onSitAnimationEnd()
    {
        if (SceneManager.GetActiveScene().name.CompareTo("IntroSequence") == 0 || transform.parent.GetComponent<NetworkObject>().IsOwner == true)
        {
            PrimaryScript.Instance.onSitDownAnimationCompleted();
        }
    }

    // Called on last frame of get up animations
    public void onGetUpAnimationEnd()
    {
        if (SceneManager.GetActiveScene().name.CompareTo("IntroSequence") == 0 || transform.parent.GetComponent<NetworkObject>().IsOwner == true)
        {
            if (myAnimator.GetBool("IsCaptain") == true)
            {
                transform.localRotation = Quaternion.Euler(0.0f, 0.0f, 0.0f);
            }
            else
            {
                myAnimator.StopPlayback();

                Vector3 char_position = transform.position;
                transform.position = char_position;
            }

            StartCoroutine(playerReadjustment());
        }
    }

    IEnumerator playerReadjustment()
    {
        Vector3 this_pos = transform.localPosition;

        float anim_time = 0.15f;
        while (anim_time > 0.0f)
        {
            anim_time = Mathf.Max(0.0f, anim_time - Time.deltaTime);

            transform.localPosition = Vector3.Lerp(Vector3.zero, this_pos, anim_time / 0.1f);
            
            yield return null;
        }

        myAnimator.SetBool("GettingUp", false);
        myAnimator.SetBool("SittingDown", false);
        PrimaryScript.Instance.onGetUpAnimationCompleted();
    }

    public void setTotalLookAt(float value)
    {
        totalLookAt = value;
    }

    public void setHeadLookAt(float value)
    {
        headLookAt = value;
    }

    public void setChestLookAt(float value)
    {
        chestLookAt = value;
    }

    public void multiplyChestLookAtBy(float value)
    {
        chestLookAt *= value;
    }

    // A callback for calculating IK
    private void OnAnimatorIK()
    {
        if (!myAnimator || !ikActive) return;

        if (ikHead)
        {
            // Set the look target position, if one has been assigned
            if (lookObj != null)
            {
                Mathf.Clamp(chestLookAt, 0f, 0.5f);
                myAnimator.SetLookAtWeight(totalLookAt, chestLookAt, headLookAt);
                myAnimator.SetLookAtPosition(lookObj.position);
            }
        }
        else
        {
            myAnimator.SetLookAtWeight(0);
        }

        float moveSpeed = lerpSpeed;
        if (!shouldAnimLerp)
        {
            moveSpeed = float.MaxValue;
        }

        if (ikRightArm && rightHandObj != null)
        {
            // Set the right hand target position and rotation, if one has been assigned
            myAnimator.SetIKPositionWeight(AvatarIKGoal.RightHand, 1);
            myAnimator.SetIKRotationWeight(AvatarIKGoal.RightHand, 1);

            rightHandPosCurrentAndGoal[0] = Vector3.MoveTowards(rightHandPosCurrentAndGoal[0], rightHandPosCurrentAndGoal[1], Time.deltaTime * moveSpeed * POSITIONAL_UPDATE_SPEED);
            rightHandRotCurrentAndGoal[0] = Quaternion.RotateTowards(rightHandRotCurrentAndGoal[0], rightHandRotCurrentAndGoal[1], Time.deltaTime * moveSpeed * ROTATIONAL_UPDATE_SPEED);
            rightHandObj.localPosition = rightHandPosCurrentAndGoal[0];
            rightHandObj.rotation = rightHandRotCurrentAndGoal[0];

            myAnimator.SetIKPosition(AvatarIKGoal.RightHand, rightHandObj.TransformPoint(rightHandObj.localPosition));
            myAnimator.SetIKRotation(AvatarIKGoal.RightHand, rightHandObj.rotation);
        }
        // If the IK is not active, set the position and rotation of the hand back to the original position
        else
        {
            myAnimator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0);
            myAnimator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0);
        }

        if (ikLeftArm && leftHandObj != null)
        {
            myAnimator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 1);
            myAnimator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 1);

            leftHandPosCurrentAndGoal[0] = Vector3.MoveTowards(leftHandPosCurrentAndGoal[0], leftHandPosCurrentAndGoal[1], Time.deltaTime * moveSpeed * POSITIONAL_UPDATE_SPEED);
            leftHandRotCurrentAndGoal[0] = Quaternion.RotateTowards(leftHandRotCurrentAndGoal[0], leftHandRotCurrentAndGoal[1], Time.deltaTime * moveSpeed * ROTATIONAL_UPDATE_SPEED);
            leftHandObj.localPosition = leftHandPosCurrentAndGoal[0];
            leftHandObj.rotation = leftHandRotCurrentAndGoal[0];

            myAnimator.SetIKPosition(AvatarIKGoal.LeftHand, leftHandObj.TransformPoint(leftHandObj.localPosition));
            myAnimator.SetIKRotation(AvatarIKGoal.LeftHand, leftHandObj.rotation);
        }
        // If the IK is not active, set the position and rotation of the hand back to the original position
        else
        {
            myAnimator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0);
            myAnimator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0);
        }
    }

    /*
    [Rpc(SendTo.NotMe)]
    public void setIKActiveRPC(bool value)
    {
        ikActive = value;
    }

    [Rpc(SendTo.NotMe)]
    public void setIKHeadRPC(bool value)
    {
        ikHead = value;
    }

    [Rpc(SendTo.NotMe)]
    public void setIKRightArmRPC(bool value)
    {
        ikRightArm = value;
    }

    [Rpc(SendTo.NotMe)]
    public void setIKLeftArmRPC(bool value)
    {
        ikLeftArm = value;
    }

    [Rpc(SendTo.NotMe)]
    public void setIKRightArmPositionRPC(Vector3 pos)
    {
       rightHandObj.transform.position = pos;
    }

    [Rpc(SendTo.NotMe)]
    public void setIKLeftArmPositionRPC(Vector3 pos)
    {
        leftHandObj.transform.position = pos;
    }
    */
}