using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Program/Experimental Records/Record Database", fileName = "ExperimentalRecordDatabase")]
public sealed class ExperimentalRecordDatabaseSO : ScriptableObject
{
    [SerializeField] private ExperimentalRecordSO[] records = Array.Empty<ExperimentalRecordSO>();

    public ExperimentalRecordSO[] Records => records ?? Array.Empty<ExperimentalRecordSO>();
}
