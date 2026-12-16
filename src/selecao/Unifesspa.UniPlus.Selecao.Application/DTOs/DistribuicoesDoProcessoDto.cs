namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using System.Text.Json.Serialization;

public sealed record DistribuicoesDoProcessoDto(
    Guid ProcessoSeletivoId, DateTimeOffset ConsultadoEm, IReadOnlyList<OfertaDistribuidaDto> Ofertas,
    [property: JsonPropertyName("_links")] DistribuicoesDoProcessoLinksDto Links);

public sealed record DistribuicoesDoProcessoLinksDto(string Self, string Processo);

public sealed record OfertaDistribuidaDto(
    Guid OfertaCursoId, string Codigo, string Nome, CursoDaOfertaDto? Curso, CampusDaOfertaDto? Campus,
    string RegimeDeTurno, IReadOnlyList<TurnoDaOfertaDto> Turnos, int Vagas, IReadOnlyList<OpcaoDistribuidaDto> Opcoes);

public sealed record CursoDaOfertaDto(Guid Id, string Codigo, string Nome, string Grau);

public sealed record CampusDaOfertaDto(Guid Id, string Codigo, string Nome, string Cidade);

public sealed record TurnoDaOfertaDto(string Codigo, string Rotulo);

public sealed record OpcaoDistribuidaDto(
    int Ordem, long TotalDeInscricoes, long SemModalidadeApurada, int Vagas, decimal? CandidatosPorVaga,
    IReadOnlyList<ModalidadeDistribuidaDto> Modalidades);

public sealed record ModalidadeDistribuidaDto(string Codigo, string Nome, long Inscricoes, int Vagas, decimal? CandidatosPorVaga);
