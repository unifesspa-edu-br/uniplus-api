namespace Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed record ConflitoDoRetornoDoInepDto(Guid OcorrenciaId, Guid InscricaoId, string? NumeroDeInscricao,
    bool Vigente, bool Pendente, IReadOnlyList<LinhaDoConflitoDto> Linhas, IReadOnlyList<CursoDoConflitoDto> Cursos);

public sealed record LinhaDoConflitoDto(int NumeroDaLinha,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? NumeroDeInscricaoNoEnemMascarado,
    IReadOnlyList<int> MesmoNumeroDoEnemQue, IReadOnlyList<NotaDoConflitoDto> Notas);

public sealed record NotaDoConflitoDto(string AreaCodigo, decimal Nota, CodigoComRotulo<SituacaoDaProvaNoEnem> Situacao);

public sealed record CursoDoConflitoDto(Guid OfertaCursoId, IReadOnlyList<ValorDaLinhaDoConflitoDto> ValoresDasLinhas,
    int? LinhaIndicada, CodigoComRotulo<MotivoDaIndicacaoDaNota> Motivo, string? AreaQueDecidiu,
    DecisaoVigenteDoConflitoDto? DecisaoVigente);

public sealed record ValorDaLinhaDoConflitoDto(int NumeroDaLinha, decimal ValorNaPrecisao, bool Eliminada);

public sealed record DecisaoVigenteDoConflitoDto(Guid Id, int NumeroDaLinha, string? DecididoPorNome, DateTimeOffset DecididoEm);
