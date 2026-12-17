namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class InscricaoNaParteDoEnvio
{
    public Guid GeracaoDeEnvioId { get; private init; }

    public Guid InscricaoId { get; private init; }

    public int NumeroDaParte { get; private init; }

    private InscricaoNaParteDoEnvio() { }

    public static InscricaoNaParteDoEnvio Registrar(Guid geracaoDeEnvioId, Guid inscricaoId, int numeroDaParte)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(geracaoDeEnvioId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(inscricaoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfLessThan(numeroDaParte, 1);
        return new InscricaoNaParteDoEnvio { GeracaoDeEnvioId = geracaoDeEnvioId, InscricaoId = inscricaoId, NumeroDaParte = numeroDaParte };
    }
}
