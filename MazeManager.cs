using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class MazeManager : MonoBehaviour
{
    [SerializeField] private GameObject panel;
    public static UnityEvent OnGoal = new UnityEvent();
    public MazeGenerator mazeGenerator;

    //private void Awake()
    //{
    //    //panel.SetActive(false);
    //    OnGoal.RemoveAllListeners();
    //    OnGoal.AddListener(() =>
    //    {
    //        //panel.SetActive(true);
    //        mazeGenerator.Start();
    //    });
    //}
}
