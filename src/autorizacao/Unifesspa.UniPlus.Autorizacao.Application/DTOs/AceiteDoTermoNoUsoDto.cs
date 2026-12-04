namespace Unifesspa.UniPlus.Autorizacao.Application.DTOs;

public sealed record AceiteDoTermoNoUsoDto(
    Guid Id, DateTimeOffset AceitoEm, Guid VersaoId, int Numero, string Resumo, IReadOnlyList<Guid> ConcessoesCobertas);
