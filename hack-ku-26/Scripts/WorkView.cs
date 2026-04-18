using Godot;
using System;
using System.Collections.Generic;

public partial class WorkView : Control
{
    private Label _questionLabel;
    private Button[] _options = new Button[4];
    private Label _statusLabel;
    
    private struct Question
    {
        public string Text;
        public string[] Options;
        public int CorrectIndex;
    }

    private List<Question> _questions = new List<Question>()
    {
        new Question { 
            Text = "What is the primary language used for XRPL.Net integration in Godot?", 
            Options = new string[] { "GDScript", "C#", "C++", "Python" }, 
            CorrectIndex = 1 
        },
        new Question { 
            Text = "Which ledger is used for high-speed, low-fee transactions in this game?", 
            Options = new string[] { "Ethereum", "Bitcoin", "XRP Ledger", "Solana" }, 
            CorrectIndex = 2 
        },
        new Question { 
            Text = "In Godot 4, what is the base class for all UI elements?", 
            Options = new string[] { "Node2D", "Control", "Spatial", "CanvasItem" }, 
            CorrectIndex = 1 
        },
        new Question { 
            Text = "What is the name of the NFT standard on XRPL?", 
            Options = new string[] { "ERC-721", "XLS-20", "BEP-2", "XLS-30" }, 
            CorrectIndex = 1 
        }
    };

    private int _currentQuestionIndex = 0;
    private int _score = 0;

    public override void _Ready()
    {
        _questionLabel = GetNode<Label>("VBoxContainer/QuestionLabel");
        _statusLabel = GetNode<Label>("VBoxContainer/StatusLabel");
        
        for (int i = 0; i < 4; i++)
        {
            _options[i] = GetNode<Button>($"VBoxContainer/GridContainer/Option{i}");
            int index = i;
            _options[i].Pressed += () => OnOptionPressed(index);
        }

        ShowQuestion();
    }

    private void ShowQuestion()
    {
        if (_currentQuestionIndex < _questions.Count)
        {
            var q = _questions[_currentQuestionIndex];
            _questionLabel.Text = q.Text;
            for (int i = 0; i < 4; i++)
            {
                _options[i].Text = q.Options[i];
                _options[i].Disabled = false;
            }
            _statusLabel.Text = $"Question {_currentQuestionIndex + 1} of {_questions.Count}";
        }
        else
        {
            CompleteWorkDay();
        }
    }

    private void OnOptionPressed(int index)
    {
        if (index == _questions[_currentQuestionIndex].CorrectIndex)
        {
            _score++;
            _statusLabel.Text = "Correct!";
        }
        else
        {
            _statusLabel.Text = "Incorrect.";
        }

        foreach (var opt in _options) opt.Disabled = true;
        
        // Delay before next question
        GetTree().CreateTimer(1.0f).Timeout += () => 
        {
            _currentQuestionIndex++;
            ShowQuestion();
        };
    }

    private async void CompleteWorkDay()
    {
        _questionLabel.Text = "Work Day Complete!";
        foreach (var opt in _options) opt.Visible = false;
        
        long baseReward = _score * 100;
        long reward = (long)(baseReward * GameState.Instance.RewardMultiplier);
        _statusLabel.Text = $"You earned ${reward} and {reward/10} XRP rewards!";
        
        GameState.Instance.AddCash(reward);
        
        // Trigger real CHD Token Issuance from Issuer to Player
        if (!string.IsNullOrEmpty(GameState.Instance.WalletAddress))
        {
            string tokensToIssue = (reward / 10).ToString();
            bool success = await XRPLManager.Instance.IssueCHDSalary(GameState.Instance.WalletAddress, tokensToIssue);
            if (success)
            {
                _statusLabel.Text += $"\n{tokensToIssue} {GameState.Instance.TokenCode} sent to your on-chain wallet!";
            }
        }
    }
}
