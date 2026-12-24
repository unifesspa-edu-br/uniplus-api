namespace Unifesspa.UniPlus.Selecao.Application.Services.PessoasDoCalculo;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As causas da eliminação de uma pessoa num curso, edição por edição.</summary>
internal static class CausasDaEliminacaoNoCalculo
{
    /// <param name="participacao">A de quem foi eliminado, com as edições carregadas.</param>
    /// <param name="avaliacao">A da versão publicada que o cálculo leu.</param>
    internal static IReadOnlyList<EliminacaoNaEdicaoDto> De(ParticipacaoNoCalculo participacao, AvaliacaoDeclarada avaliacao) =>
        [.. participacao.Edicoes.OrderBy(static edicao => edicao.EdicaoCodigo, StringComparer.Ordinal).Select(edicao => new EliminacaoNaEdicaoDto(
            edicao.EdicaoCodigo, edicao.FaltouARedacao, Da(edicao, avaliacao)))];

    /// <summary>As de uma edição só; vazia na edição válida.</summary>
    internal static IReadOnlyList<CausaDaEliminacaoDto> Da(EdicaoComparadaNaNota edicao, AvaliacaoDeclarada avaliacao) =>
        Das(CausaDaEliminacao.Da(edicao), avaliacao);

    /// <summary>As causas já reunidas, na ordem e com o texto do documento do resultado.</summary>
    internal static IReadOnlyList<CausaDaEliminacaoDto> Das(IEnumerable<CausaDaEliminacao> causas, AvaliacaoDeclarada avaliacao) =>
        [.. CausaDaEliminacao.NaOrdemDeApresentacao(causas, avaliacao).Select(causa => Causa(causa, avaliacao))];

    private static CausaDaEliminacaoDto Causa(CausaDaEliminacao causa, AvaliacaoDeclarada avaliacao)
    {
        (string codigo, string rotulo) = causa.PosicaoDaRegra is { } posicao
            ? DaRegra(CausaDaEliminacao.ParametrosDaRegra(posicao, avaliacao).RegraCorrespondente())
            : (causa.Situacao.Codigo(), causa.Situacao.Rotulo());
        return new(codigo, rotulo, TextosDaCausaDaEliminacao.De(causa, avaliacao));
    }

    private static (string Codigo, string Rotulo) DaRegra(RegraDeEliminacaoPorCalculo regra) => (regra.Codigo(), regra.Rotulo());
}
