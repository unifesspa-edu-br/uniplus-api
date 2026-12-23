namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Um motivo de decisão que o edital escolheu para a banca, com o sentido dele.</summary>
public sealed record MotivoDoParecer(Guid Id, SentidoDoMotivo Sentido);
