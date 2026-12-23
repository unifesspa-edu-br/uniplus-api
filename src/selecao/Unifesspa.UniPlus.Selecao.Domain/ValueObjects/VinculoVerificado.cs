namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A chamada para a qual o vínculo foi verificado: a fase e o número dela no processo seletivo da inscrição.</summary>
public sealed record ChamadaDaVerificacao(string FaseChave, int Numero);

/// <summary>O que o sistema acadêmico respondeu sobre o vínculo ativo de graduação de uma pessoa, e quando.</summary>
public sealed record VinculoVerificado(bool PossuiVinculo, DateTimeOffset ConsultadaEm);
