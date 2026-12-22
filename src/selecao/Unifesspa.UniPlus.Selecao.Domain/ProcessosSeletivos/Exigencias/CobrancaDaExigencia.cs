namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Como as regras de comprovação cobram uma exigência: se ela está em grupo de quantidade mínima, se se repete por grupo do formulário,
/// quantas apresentações pede e como elas se distinguem.
/// </summary>
internal sealed record CobrancaDaExigencia(bool EmGrupoDeQuantidadeMinima, bool Repete, int Apresentacoes, DistincaoDasApresentacoes? Distincao)
{
    /// <summary>Se o envio que atende à <paramref name="recebida"/> entrega tudo o que esta cobrança pede.</summary>
    internal bool GarantidaPor(CobrancaDaExigencia recebida) =>
        !Repete && Apresentacoes <= recebida.Apresentacoes
        && (Distincao is null || Distincao.GarantidaPor(recebida.Distincao, recebida.Apresentacoes, Apresentacoes));

    internal static CobrancaDaExigencia De(Guid documentoExigidoId, IReadOnlyList<RegraDeComprovacao> regras)
    {
        RegraDeComprovacao[] caminho = [.. DaRegraAteARaiz(documentoExigidoId, regras)];
        RegraDeComprovacao? doDocumento = caminho.Length > 0 ? caminho[0] : null;

        return new(
            caminho.Any(static regra => regra.Forma == FormaDeComprovacao.QuantidadeMinimaDeItens),
            caminho.Any(static regra => regra.GrupoDoFormularioParaRepeticao is not null),
            doDocumento?.QuantidadeMinima ?? RegraDeComprovacao.QuantidadeMinimaPadrao,
            doDocumento?.Distincao);
    }

    private static IEnumerable<RegraDeComprovacao> DaRegraAteARaiz(Guid documentoExigidoId, IReadOnlyList<RegraDeComprovacao> regras)
    {
        RegraDeComprovacao? regra = regras.FirstOrDefault(candidata => candidata.DocumentoExigidoId == documentoExigidoId);
        while (regra is not null)
        {
            yield return regra;
            Guid? queContem = regra.RegraQueContemId;
            regra = queContem is null ? null : regras.FirstOrDefault(candidata => candidata.Id == queContem);
        }
    }
}
