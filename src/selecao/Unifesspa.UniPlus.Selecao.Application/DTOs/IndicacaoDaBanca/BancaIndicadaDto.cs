namespace Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;

/// <summary>Quantas pessoas receberam a banca e quando. Não cita pessoa nem banca.</summary>
public sealed record BancaIndicadaDto(int Quantidade, DateTimeOffset IndicadasEm);
