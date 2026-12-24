using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonShooter
{
    // Таблица на экране: по одному Text на колонку (так колонки ровные при пропорциональном шрифте).
    public class TableView : MonoBehaviour
    {
        public Text[] columns;

        public void Set(IList<string[]> rows)
        {
            for (int c = 0; c < columns.Length; c++)
            {
                var sb = new StringBuilder();
                for (int r = 0; r < rows.Count; r++)
                {
                    if (c < rows[r].Length) sb.Append(rows[r][c]);
                    sb.Append('\n');
                }
                columns[c].text = sb.ToString();
            }
        }
    }
}
