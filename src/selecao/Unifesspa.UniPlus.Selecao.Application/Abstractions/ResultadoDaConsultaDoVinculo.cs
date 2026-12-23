namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>
/// O que a consulta do vínculo ativo devolveu: <see cref="VinculosObtidos"/> ou <see cref="VinculosNaoObtidos"/>.
/// </summary>
public abstract record ResultadoDaConsultaDoVinculo
{
    private protected ResultadoDaConsultaDoVinculo()
    {
    }
}

/// <summary>
/// O sistema acadêmico respondeu por todas as pessoas consultadas: verdadeiro para quem tem vínculo ativo de graduação.
/// Quem ele não conhece vem como falso.
/// </summary>
public sealed record VinculosObtidos(IReadOnlyDictionary<Cpf, bool> PossuiVinculoAtivo) : ResultadoDaConsultaDoVinculo;

/// <summary>Não se sabe o vínculo de nenhuma das pessoas consultadas.</summary>
public sealed record VinculosNaoObtidos(MotivoDaConsultaNaoObtida Motivo) : ResultadoDaConsultaDoVinculo;
