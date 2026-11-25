using System.Collections.Generic;
using UnityEngine;

// Root of a level edit copy: which chapter it belongs to and every object it had when it was made (see LevelEdits.cs).
public class EditRoot : MonoBehaviour
{
    public int chapter = 1;
    public List<string> bakedKeys = new List<string>();
}
