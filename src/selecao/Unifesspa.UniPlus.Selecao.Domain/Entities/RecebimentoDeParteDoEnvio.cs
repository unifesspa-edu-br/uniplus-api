namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Registro do recebimento do retorno de uma parte do envio ao INEP.</summary>
public sealed class RecebimentoDeParteDoEnvio : IForensicEntity
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid GeracaoDeEnvioId { get; private init; }
    public int NumeroDaParte { get; private init; }
    public Guid ImportacaoId { get; private init; }
    public string RecebidoPor { get; private init; } = null!;
    public string? RecebidoPorNome { get; private init; }
    public DateTimeOffset RecebidoEm { get; private init; }

    private RecebimentoDeParteDoEnvio() { }

    public static RecebimentoDeParteDoEnvio Registrar(
        Guid geracaoDeEnvioId, int numeroDaParte, Guid importacaoId, AutoriaDoRegistro autoria)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(geracaoDeEnvioId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfLessThan(numeroDaParte, 1);
        ArgumentOutOfRangeException.ThrowIfEqual(importacaoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(autoria);
        return new RecebimentoDeParteDoEnvio
        {
            GeracaoDeEnvioId = geracaoDeEnvioId,
            NumeroDaParte = numeroDaParte,
            ImportacaoId = importacaoId,
            RecebidoPor = autoria.RegistradoPor,
            RecebidoPorNome = autoria.RegistradoPorNome,
            RecebidoEm = autoria.RegistradoEm
        };
    }
}
