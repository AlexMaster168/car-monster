using UnityEngine;

namespace CarMonster
{
    /// <summary>
    /// Невидимый бортик вдоль края трассы: не даёт вылететь вбок (с эстакады, на вираже, в прыжке).
    /// Удар о него не ломает машину (TakedownSystem пропускает такие стены), пули и ракеты
    /// пролетают сквозь (слой Ignore Raycast исключён из маски оружия), а лучи ИИ его видят.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class TrackBoundary : MonoBehaviour
    {
        /// <summary>Слой бортиков (встроенный Ignore Raycast).</summary>
        public const int Layer = 2;
        public const int LayerMaskBit = 1 << Layer;
    }
}
