namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;

/// <summary>O processo e o lugar da decisão, sem inscrição nem dados de pessoa.</summary>
public sealed record EnderecoDoJulgamento(Guid ProcessoSeletivoId, LugarDaDecisao Lugar);
