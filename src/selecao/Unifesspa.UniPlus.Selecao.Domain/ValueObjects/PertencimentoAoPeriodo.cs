namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using System.Linq.Expressions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal static class PertencimentoAoPeriodo
{
    private static readonly Expression<Func<DateTimeOffset, DateTimeOffset, DateTimeOffset, bool>> Regra =
        (inicio, fim, instante) => inicio <= instante && instante < fim;

    public static bool Contem(DateTimeOffset inicio, DateTimeOffset fim, DateTimeOffset instante) =>
        Regra.Compile()(inicio, fim, instante);

    public static Expression<Func<SubstituicaoNaBanca, bool>> SubstituicaoRegistrada(DateTimeOffset instante)
    {
        ParameterExpression substituicao = Expression.Parameter(typeof(SubstituicaoNaBanca), "substituicao");
        Expression[] valores = [Expression.Property(substituicao, nameof(SubstituicaoNaBanca.IniciadaEm)),
            Expression.Property(substituicao, nameof(SubstituicaoNaBanca.EncerradaEm)), Expression.Constant(instante)];
        Expression pertence = new SubstituirParametros(Regra.Parameters, valores).Visit(Regra.Body);
        Expression registrada = Expression.LessThanOrEqual(Expression.Property(substituicao, nameof(SubstituicaoNaBanca.RegistradaEm)), valores[2]);
        return Expression.Lambda<Func<SubstituicaoNaBanca, bool>>(Expression.AndAlso(registrada, pertence), substituicao);
    }

    private sealed class SubstituirParametros(IReadOnlyList<ParameterExpression> parametros, IReadOnlyList<Expression> valores) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node)
        {
            for (int i = 0; i < parametros.Count; i++)
            {
                if (parametros[i] == node) { return valores[i]; }
            }
            return base.VisitParameter(node);
        }
    }
}
