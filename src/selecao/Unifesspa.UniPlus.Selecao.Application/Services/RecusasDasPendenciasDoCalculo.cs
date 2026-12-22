namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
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
    internal static IReadOnlyList<DomainError> Agrupar(IReadOnlyList<PendenciaDoCalculo> pendencias, VagasDeclaradas vagas)
    {
        IReadOnlyDictionary<Guid, string> cursos = NomesDosCursos(vagas);
        return [.. pendencias.GroupBy(static item => (item.Causa, item.OfertaCursoOrigemId, item.Edicao))
            .Select(grupo => Recusa(grupo.Key.Causa, cursos[grupo.Key.OfertaCursoOrigemId], grupo.Key.Edicao, grupo.Count()))];
    }

    /// <summary>O nome de cada curso do processo; quando dois têm o mesmo, o nome completo, com unidade, cidade e turno.</summary>
    internal static IReadOnlyDictionary<Guid, string> NomesDosCursos(VagasDeclaradas vagas)
    {
        HashSet<string?> repetidos = [.. vagas.DistribuicaoVagas.GroupBy(static oferta => oferta.OfertaCurso?.CursoNome, StringComparer.Ordinal)
            .Where(static grupo => grupo.Count() > 1).Select(static grupo => grupo.Key)];
        return vagas.DistribuicaoVagas.ToDictionary(static oferta => oferta.OfertaCursoOrigemId, oferta => oferta.OfertaCurso switch
        {
            null => "Curso sem nome no edital",
            { } copia when repetidos.Contains(copia.CursoNome) => OfertaDeCursoCertameDto.DaCopia(oferta.OfertaCursoOrigemId, copia).Nome,
            { } copia => copia.CursoNome,
        });
    }

    private static DomainError Recusa(CausaDaPendenciaDoCalculo causa, string curso, EdicaoDoEnemDaNota? edicao, int quantidade)
    {
        (string codigo, string oQueFalta) = Causa(causa);
        string onde = edicao is null ? curso : $"{curso}, ENEM {edicao.Codigo}";
        string quantas = quantidade == 1 ? "1 inscrição" : $"{quantidade} inscrições";
        return new(codigo, $"{onde}: {quantas} {oQueFalta}. Veja quais são na consulta de pendências.");
    }

    private static (string Codigo, string OQueFalta) Causa(CausaDaPendenciaDoCalculo causa) => causa switch
    {
        CausaDaPendenciaDoCalculo.ConflitoDoInep => (CalculoDaClassificacaoErrorCodes.ConflitoDoInepPendente, "com conflito do INEP sem decisão da banca"),
        CausaDaPendenciaDoCalculo.ConsultaAoInepIncompleta => (CalculoDaClassificacaoErrorCodes.ConsultaDoInepIncompleta, "com a consulta ao INEP ainda não gerada ou não respondida por inteiro"),
        CausaDaPendenciaDoCalculo.SemModalidade => (CalculoDaClassificacaoErrorCodes.InscricaoSemModalidade, "sem modalidade de concorrência"),
        CausaDaPendenciaDoCalculo.NotaAusente => (CalculoDaClassificacaoErrorCodes.NotaDaEtapaAusente, "sem nota"),
        CausaDaPendenciaDoCalculo.NotaDivergente => (CalculoDaClassificacaoErrorCodes.NotaDivergeDosPesosVigentes, "com nota calculada com pesos diferentes dos atuais"),
        CausaDaPendenciaDoCalculo.DadoDeDesempateAusente => (CalculoDaClassificacaoErrorCodes.DadoDeDesempateAusente, "em empate sem o dado que o critério de desempate compara"),
        _ => throw new ArgumentOutOfRangeException(nameof(causa), causa, "Causa sem texto."),
    };
}
