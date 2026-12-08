namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using System.Text.Json;

using Domain.Entities;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Uma regra do pedido, conferida com as recusas acumuladas (ADR-0125). A forma da regra (ordem e código
/// contribuído) e a forma das condições não dependem uma da outra e saem juntas. A semântica do predicado, contra o
/// vocabulário e a oferta do processo, é conferida sobre as condições aceitas, mesmo quando outras são recusadas.
/// Os campos vêm relativos à regra: <c>ordem</c>, <c>contribui</c> e
/// <c>quando[cláusula][condição].campo</c>.
/// </summary>
internal sealed class RegraDeDerivacaoInformada
{
    private readonly RegraDerivacaoInput _entrada;
    private readonly List<(int Clausula, CondicaoDnf Condicao)> _linhas = [];
    private readonly PredicadoDnf? _predicado;

    private RegraDeDerivacaoInformada(RegraDerivacaoInput entrada)
    {
        _entrada = entrada;
        PredicadoLido lido = EntradaDeRegras.LerPredicado(entrada.Quando);
        List<FieldError> recusas = [.. RegraDerivacaoConfigurada.ValidarFormaBasica(entrada.Ordem, entrada.Contribui)];
        recusas.AddRange(lido.Recusas.Select(NoPredicado));
        if (lido.ParaAConferencia is { } predicado)
        {
            _linhas = [.. predicado.NasPosicoes.Select(static condicao => (condicao.Clausula, condicao.Condicao))];
            _predicado = predicado;
        }

        RecusasDeForma = recusas;
    }

    /// <summary>As recusas de forma da regra e das condições, na ordem em que o pedido as traz.</summary>
    public IReadOnlyList<FieldError> RecusasDeForma { get; }

    public static RegraDeDerivacaoInformada De(RegraDerivacaoInput entrada)
    {
        ArgumentNullException.ThrowIfNull(entrada);

        return new RegraDeDerivacaoInformada(entrada);
    }

    /// <summary>
    /// A semântica do predicado: dado citado no vocabulário e disponível na configuração final, operador e valor
    /// do domínio do dado. Confere as condições aceitas nas posições originais do pedido.
    /// </summary>
    public IReadOnlyList<FieldError> RecusasDeSemantica(
        IReadOnlyDictionary<string, DescritorDadoCandidato> vocabulario,
        IReadOnlySet<string> universo,
        IReadOnlyDictionary<string, DominioDeValores> dominiosDinamicos) =>
        _predicado is null
            ? []
            : [.. PredicadoDnfValidador.Validar(_predicado, vocabulario, universo, dominiosDinamicos).Errors.Select(NoPredicado)];

    public IEnumerable<(string Dado, JsonElement Valor)> Comparacoes => _linhas.Select(static linha => (linha.Condicao.Dado, linha.Condicao.Valor));

    public string? Contribui => _entrada.Contribui?.Trim();

    public IEnumerable<string> DadosCitados => _predicado?.DadosCitados ?? [];

    /// <summary>A regra como se grava. Só vale para a regra sem recusa de forma.</summary>
    public Result<RegraDerivacaoConfigurada> Montar()
    {
        List<CondicaoRegraDerivacao> condicoes = [];
        foreach ((int clausula, CondicaoDnf condicao) in _linhas)
        {
            Result<CondicaoRegraDerivacao> criada = CondicaoRegraDerivacao.Criar(clausula, condicao.Dado, condicao.Operador, condicao.Valor);
            if (criada.IsFailure)
            {
                return Result<RegraDerivacaoConfigurada>.Failure(criada.Error!);
            }

            condicoes.Add(criada.Value!);
        }

        return RegraDerivacaoConfigurada.Criar(_entrada.Ordem.GetValueOrDefault(), _entrada.Contribui, condicoes);
    }

    private static FieldError NoPredicado(FieldError recusa) => recusa.NoCaminhoDoItem("quando");
}
