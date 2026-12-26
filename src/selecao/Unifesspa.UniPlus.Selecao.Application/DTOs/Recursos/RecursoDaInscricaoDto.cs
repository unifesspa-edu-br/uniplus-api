namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;

using System.ComponentModel;

/// <summary>Um prazo de recurso aberto para a pessoa candidata, com o que ela pode fazer nele agora.</summary>
/// <param name="PrazoDeRecursoId">O identificador do prazo, que compõe o endereço do recurso.</param>
/// <param name="Resultado">O resultado publicado contra o qual cabe o recurso.</param>
/// <param name="Prazo">O período em que o recurso é aceito.</param>
/// <param name="DecisoesContestaveis">As decisões que a pessoa pode contestar neste prazo.</param>
/// <param name="Recurso">O recurso já apresentado; nulo quando não há.</param>
/// <param name="PodeApresentar">Se a pessoa pode apresentar o recurso agora.</param>
/// <param name="PodeAlterar">Se a pessoa pode alterar agora o recurso apresentado.</param>
/// <param name="Impedimento">Por que a pessoa não pode apresentar nem alterar; nulo quando pode.</param>
public sealed record RecursoDaInscricaoDto(
    Guid PrazoDeRecursoId,
    ResultadoRecorrivelDto Resultado,
    PrazoDeRecursoAbertoDto Prazo,
    IReadOnlyList<DecisaoContestavelDto> DecisoesContestaveis,
    SituacaoDoRecursoApresentadoDto? Recurso,
    bool PodeApresentar,
    bool PodeAlterar,
    ImpedimentoDoRecursoDto? Impedimento);

/// <summary>O resultado publicado contra o qual cabe o recurso.</summary>
public sealed record ResultadoRecorrivelDto(string TipoCodigo, string TipoNome, int? Ciclo, DateTimeOffset PublicadoEm);

/// <summary>Uma decisão que a pessoa pode contestar.</summary>
public sealed record DecisaoContestavelDto(
    DecisaoContestadaDto Decisao,
    [property: Description("O nome do tipo da decisão, para exibir.")] string Descricao,
    [property: Description("O nome da fase ou da etapa em que a decisão foi tomada.")] string Lugar,
    [property: Description("Se o recurso já apresentado contesta esta decisão.")] bool Contestada);

/// <summary>A situação do recurso já apresentado.</summary>
public sealed record SituacaoDoRecursoApresentadoDto(int VersaoAtual, DateTimeOffset ApresentadoEm, DateTimeOffset UltimaVersaoEm);

/// <summary>O motivo que impede a pessoa de recorrer agora.</summary>
public sealed record ImpedimentoDoRecursoDto(string Codigo, string Mensagem);
