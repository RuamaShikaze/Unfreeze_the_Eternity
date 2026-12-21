using System;
using System.Globalization;

namespace Unfreeze.Eternity.Battle
{
    /// <summary>Reserved built-in variable names for <see cref="ValueExpression"/>.</summary>
    public static class EffectValueVariables
    {
        public const string CostX = "cost_x";
        public const string PlayedCardsBefore = "played_cards_before";

        public static bool IsBuiltIn(string name)
        {
            return name == CostX || name == PlayedCardsBefore;
        }
    }

    /// <summary>
    /// A composable floating-point value expression evaluated against an <see cref="EffectContext"/>.
    /// Arithmetic stays floating-point; effects floor only when converting the final value to an
    /// integer for play. Structural integers (steps, rounds, status stacks, cell ids) stay plain
    /// integers for now.
    /// </summary>
    public abstract class ValueExpression
    {
        private static readonly ValueExpression CostXExpression =
            new VariableValueExpression(EffectValueVariables.CostX);
        private static readonly ValueExpression PlayedCardsBeforeExpression =
            new VariableValueExpression(EffectValueVariables.PlayedCardsBefore);

        protected ValueExpression()
        {
        }

        /// <summary>The locked/modified X value of the resolving action.</summary>
        public static ValueExpression X
        {
            get { return CostXExpression; }
        }

        /// <summary>Number of cards counted as played before this card.</summary>
        public static ValueExpression PlayedCardsBefore
        {
            get { return PlayedCardsBeforeExpression; }
        }

        public static ValueExpression Constant(int value)
        {
            return new ConstantValueExpression(value);
        }

        public static ValueExpression Constant(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Value must be finite.");
            }
            return new ConstantValueExpression(value);
        }

        public static ValueExpression Variable(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Variable name must be non-empty.", nameof(name));
            }
            return new VariableValueExpression(name);
        }

        public abstract double Evaluate(EffectContext context);

        /// <summary>Evaluates and applies the final floor conversion used by effect parameters.</summary>
        public int EvaluateInt(EffectContext context)
        {
            double value = Evaluate(context);
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new BattleRuleException("Effect value expression produced a non-finite result.");
            }
            double floored = Math.Floor(value + 1e-9);
            if (floored > int.MaxValue || floored < int.MinValue)
            {
                throw new BattleRuleException("Effect value expression result is outside the integer range.");
            }
            return (int)floored;
        }

        public virtual bool TryGetConstant(out double value)
        {
            value = 0;
            return false;
        }

        public bool IsConstant
        {
            get
            {
                double ignored;
                return TryGetConstant(out ignored);
            }
        }

        public double ConstantValue
        {
            get
            {
                double value;
                if (!TryGetConstant(out value))
                {
                    throw new InvalidOperationException("The expression is not constant.");
                }
                return value;
            }
        }

        public static ValueExpression operator +(ValueExpression left, ValueExpression right)
        {
            return new BinaryValueExpression(Require(left, nameof(left)), BinaryOperator.Add, Require(right, nameof(right)));
        }

        public static ValueExpression operator -(ValueExpression left, ValueExpression right)
        {
            return new BinaryValueExpression(Require(left, nameof(left)), BinaryOperator.Subtract, Require(right, nameof(right)));
        }

        public static ValueExpression operator *(ValueExpression left, ValueExpression right)
        {
            return new BinaryValueExpression(Require(left, nameof(left)), BinaryOperator.Multiply, Require(right, nameof(right)));
        }

        public static ValueExpression operator /(ValueExpression left, ValueExpression right)
        {
            return new BinaryValueExpression(Require(left, nameof(left)), BinaryOperator.Divide, Require(right, nameof(right)));
        }

        public static implicit operator ValueExpression(int value)
        {
            return Constant(value);
        }

        public static implicit operator ValueExpression(double value)
        {
            return Constant(value);
        }

        private static ValueExpression Require(ValueExpression value, string parameterName)
        {
            if (value == null)
            {
                throw new ArgumentNullException(parameterName);
            }
            return value;
        }
    }

    internal enum BinaryOperator
    {
        Add,
        Subtract,
        Multiply,
        Divide
    }

    internal sealed class ConstantValueExpression : ValueExpression
    {
        private readonly double _value;

        public ConstantValueExpression(double value)
        {
            _value = value;
        }

        public override double Evaluate(EffectContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }
            return _value;
        }

        public override bool TryGetConstant(out double value)
        {
            value = _value;
            return true;
        }

        public override string ToString()
        {
            return _value.ToString(CultureInfo.InvariantCulture);
        }
    }

    internal sealed class VariableValueExpression : ValueExpression
    {
        private readonly string _name;

        public VariableValueExpression(string name)
        {
            _name = name;
        }

        public override double Evaluate(EffectContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }
            if (_name == EffectValueVariables.CostX)
            {
                return context.X;
            }
            if (_name == EffectValueVariables.PlayedCardsBefore)
            {
                return context.PlayedCardsBeforeThisCard;
            }
            double value;
            if (context.TryGetVariable(_name, out value))
            {
                return value;
            }
            throw new BattleRuleException("Unknown effect value variable '" + _name + "'.");
        }

        public override string ToString()
        {
            return _name;
        }
    }

    internal sealed class BinaryValueExpression : ValueExpression
    {
        private readonly ValueExpression _left;
        private readonly BinaryOperator _operator;
        private readonly ValueExpression _right;

        public BinaryValueExpression(ValueExpression left, BinaryOperator op, ValueExpression right)
        {
            _left = left;
            _operator = op;
            _right = right;
        }

        public override double Evaluate(EffectContext context)
        {
            double left = _left.Evaluate(context);
            double right = _right.Evaluate(context);
            switch (_operator)
            {
                case BinaryOperator.Add:
                    return left + right;
                case BinaryOperator.Subtract:
                    return left - right;
                case BinaryOperator.Multiply:
                    return left * right;
                case BinaryOperator.Divide:
                    if (Math.Abs(right) < double.Epsilon)
                    {
                        throw new BattleRuleException("Effect value expression divides by zero.");
                    }
                    return left / right;
                default:
                    throw new InvalidOperationException("Unknown binary operator.");
            }
        }

        public override bool TryGetConstant(out double value)
        {
            double left;
            double right;
            if (_left.TryGetConstant(out left) && _right.TryGetConstant(out right))
            {
                switch (_operator)
                {
                    case BinaryOperator.Add:
                        value = left + right;
                        return true;
                    case BinaryOperator.Subtract:
                        value = left - right;
                        return true;
                    case BinaryOperator.Multiply:
                        value = left * right;
                        return true;
                    case BinaryOperator.Divide:
                        if (Math.Abs(right) < double.Epsilon)
                        {
                            value = 0;
                            return false;
                        }
                        value = left / right;
                        return true;
                }
            }
            value = 0;
            return false;
        }

        public override string ToString()
        {
            string op;
            switch (_operator)
            {
                case BinaryOperator.Add:
                    op = "+";
                    break;
                case BinaryOperator.Subtract:
                    op = "-";
                    break;
                case BinaryOperator.Multiply:
                    op = "*";
                    break;
                default:
                    op = "/";
                    break;
            }
            return "(" + _left + " " + op + " " + _right + ")";
        }
    }
}
