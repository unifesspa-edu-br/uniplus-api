namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Resume as pendências das inscrições em uma recusa por causa, curso e edição, só com a quantidade: os números das inscrições saem
/// apenas na consulta de pendências.
/// </summary>
internal static class RecusasDasPendenciasDoCalculo
{
    /// <param name="indicaAConsulta">
    /// Falso para quem não tem a permissão da consulta de pendências: a mensagem não manda a pessoa para onde ela não entra.
    /// </param>
    internal static IReadOnlyList<DomainError> Agrupar(
        IReadOnlyList<PendenciaDoCalculo> pendencias, VagasDeclaradas vagas, bool indicaAConsulta = true)
    {
        IReadOnlyDictionary<Guid, string> cursos = NomesDosCursosDoProcesso.De(vagas);
        string ondeVer = indicaAConsulta ? " Veja quais são na consulta de pendências." : string.Empty;
        return [.. pendencias.GroupBy(static item => (item.Causa, item.OfertaCursoOrigemId, item.Edicao))
            .Select(grupo => Recusa(grupo.Key.Causa, cursos[grupo.Key.OfertaCursoOrigemId], grupo.Key.Edicao, grupo.Count(), ondeVer))];
    }

    private static DomainError Recusa(CausaDaPendenciaDoCalculo causa, string curso, EdicaoDoEnemDaNota? edicao, int quantidade, string ondeVer)
    {
        (string codigo, string oQueFalta) = Causa(causa);
        string onde = edicao is null ? curso : $"{curso}, ENEM {edicao.Codigo}";
        string quantas = quantidade == 1 ? "1 inscrição" : $"{quantidade} inscrições";
        return new(codigo, $"{onde}: {quantas} {oQueFalta}.{ondeVer}");
    }

    private static (string Codigo, string OQueFalta) Causa(CausaDaPendenciaDoCalculo causa) => causa switch
    {
        CausaDaPendenciaDoCalculo.ConflitoDoInep => (CalculoDaClassificacaoErrorCodes.ConflitoDoInepPendente, "com conflito do INEP sem decisão da banca"),
        CausaDaPendenciaDoCalculo.ConsultaAoInepIncompleta => (CalculoDaClassificacaoErrorCodes.ConsultaDoInepIncompleta, "com a consulta ao INEP ainda não gerada ou não respondida por inteiro"),
        CausaDaPendenciaDoCalculo.SemModalidade => (CalculoDaClassificacaoErrorCodes.InscricaoSemModalidade, "sem modalidade de concorrência"),
        CausaDaPendenciaDoCalculo.NotaAusente => (CalculoDaClassificacaoErrorCodes.NotaDaEtapaAusente, "sem nota"),
        CausaDaPendenciaDoCalculo.NotaDivergente => (CalculoDaClassificacaoErrorCodes.NotaDivergeDosPesosVigentes, "com nota calculada com pesos diferentes dos atuais"),
        CausaDaPendenciaDoCalculo.DadoDeDesempateAusente => (CalculoDaClassificacaoErrorCodes.DadoDeDesempateAusente, "em empate sem o dado que o critério de desempate compara"),
        CausaDaPendenciaDoCalculo.LinhasDoInepEliminadas => (CalculoDaClassificacaoErrorCodes.LinhasDoInepEliminadas, "com todas as linhas do INEP eliminadas"),
        CausaDaPendenciaDoCalculo.SemCursoDaListaDeEspera => (CalculoDaClassificacaoErrorCodes.CursoDaListaDeEsperaAusente, "sem vaga e sem a indicação do curso da lista de espera"),
        _ => throw new ArgumentOutOfRangeException(nameof(causa), causa, "Causa sem texto."),
    };
}
