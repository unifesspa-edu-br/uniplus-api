namespace Unifesspa.UniPlus.Ingresso.Application.DTOs;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>Os totais da lista que uma chamada teria. Não traz pessoa alguma.</summary>
public sealed record PropostaDaChamadaDto(
    int Numero,
    Guid AtoDaClassificacaoId,
    Guid VersaoConfiguracaoId,
    string ResumoDaProposta,
    int TotalDeConvocados,
    IReadOnlyList<CursoDaPropostaDto> Cursos)
{
    /// <summary>
    /// As análises sem banca para as pessoas da chamada; ausente para quem não pode ver os dados sensíveis e quando não foi
    /// possível apurar.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AvisosSobreAsBancasDto? AvisosSobreAsBancas { get; init; }

    internal static PropostaDaChamadaDto De(PropostaDaChamada proposta, AnalisesSemBanca? semBanca) => new(
        proposta.Numero,
        proposta.AtoDaClassificacaoId,
        proposta.VersaoConfiguracaoId,
        proposta.CalcularResumo(),
        proposta.TotalDeConvocados,
        [.. proposta.Cursos.Select(CursoDaPropostaDto.De)])
    {
        AvisosSobreAsBancas = AvisosSobreAsBancasDto.De(semBanca),
    };
}

/// <summary>Um curso da proposta. As vagas são do curso; os convocados, da modalidade pela qual ocuparam a vaga.</summary>
public sealed record CursoDaPropostaDto(
    OfertaDaPropostaDto Curso,
    int VagasOfertadas,
    int VagasSemCandidato,
    IReadOnlyList<ConvocadosNaModalidadeDto> Convocados)
{
    internal static CursoDaPropostaDto De(CursoDaProposta curso) => new(
        OfertaDaPropostaDto.De(curso),
        curso.VagasOfertadas,
        curso.VagasSemCandidato,
        [.. curso.Convocados
            .GroupBy(static convocado => convocado.Grupo.Modalidade)
            .OrderBy(static grupo => grupo.Key.Codigo, StringComparer.Ordinal)
            .Select(static grupo => new ConvocadosNaModalidadeDto(grupo.Key.Codigo, grupo.Key.Nome, grupo.Count()))]);
}

/// <summary>O curso, como a versão do edital o publicou.</summary>
public sealed record OfertaDaPropostaDto(
    Guid OfertaCursoId,
    string Codigo,
    string Nome,
    string Grau,
    string UnidadeOfertante,
    string Cidade,
    string RegimeDeTurno)
{
    internal static OfertaDaPropostaDto De(CursoDaProposta curso) => new(
        curso.OfertaCursoId,
        curso.Oferta.Codigo,
        curso.Oferta.CursoNome,
        curso.Oferta.CursoGrau,
        curso.Oferta.UnidadeOfertanteNome,
        curso.Oferta.CidadeDoLocalDeOferta,
        curso.Oferta.RegimeDeTurno);
}

/// <summary>Quantas pessoas do curso serão convocadas numa modalidade.</summary>
public sealed record ConvocadosNaModalidadeDto(string ModalidadeCodigo, string ModalidadeNome, int Quantidade);
