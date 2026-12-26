namespace Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;

/// <summary>A sessão gravada e a versão dela, que a próxima alteração informa.</summary>
public sealed record SessaoDaBancaGravadaDto(Guid Id, int VersaoDaSessao);
