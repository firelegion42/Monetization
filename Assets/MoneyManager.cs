using UnityEngine;

public class MoneyManager : MonoBehaviour
{
    private int currentMoney;


    public void AddMoney(int amount)
    {
        currentMoney += amount;
        Debug.Log("Added money, current amount is " + currentMoney);
    }
}
