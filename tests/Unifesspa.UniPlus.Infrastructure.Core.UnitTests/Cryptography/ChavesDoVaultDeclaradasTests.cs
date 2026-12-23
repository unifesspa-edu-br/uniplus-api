namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Cryptography;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;

public sealed class ChavesDoVaultDeclaradasTests
{
    private static readonly IReadOnlyList<ChaveDoVault> Declaradas =
        ChavesDoVaultDeclaradas.AlcancadasAPartirDe(typeof(ChavesDoVaultDeclaradasTests).Assembly);

    [Fact]
    public void AlcancadasAPartirDe_ConstanteMarcadaNaoPublica_EntraComOUsoDeclarado() =>
        Declaradas.Should().Contain(new ChaveDoVault(ChavesMarcadas.NaoPublica, UsoDaChaveDoVault.CalcularHmac));

    [Fact]
    public void AlcancadasAPartirDe_MesmoNomeEMesmoUso_EntraUmaVez() =>
        Declaradas.Should().ContainSingle(static chave => chave.Nome == ChavesMarcadas.Repetida);

    [Fact]
    public void AlcancadasAPartirDe_MesmoNomeComUsosDiferentes_EntraUmaVezPorUso() =>
        Declaradas.Where(static chave => chave.Nome == ChavesMarcadas.ComDoisUsos).Select(static chave => chave.Uso)
            .Should().BeEquivalentTo([UsoDaChaveDoVault.CifrarEDecifrar, UsoDaChaveDoVault.CalcularHmac]);

    [Fact]
    public void AlcancadasAPartirDe_ConstanteSemAMarca_FicaDeFora() =>
        Declaradas.Should().NotContain(static chave => chave.Nome == ChavesMarcadas.SemMarca);

    [Fact]
    public void AlcancadasAPartirDe_ProjetoReferenciado_TrazAsChavesDele() =>
        Declaradas.Should().Contain(
        [
            new ChaveDoVault(PedidoDeEmail.NomeDaChaveDeCifra, UsoDaChaveDoVault.CifrarEDecifrar),
            new ChaveDoVault(IdempotencyOptions.EncryptionKeyName, UsoDaChaveDoVault.CifrarEDecifrar),
        ]);

    private static class ChavesMarcadas
    {
        [ChaveDoVault(UsoDaChaveDoVault.CalcularHmac)]
        internal const string NaoPublica = "teste-nao-publica";

        [ChaveDoVault(UsoDaChaveDoVault.CifrarEDecifrar)]
        public const string Repetida = "teste-repetida";

        [ChaveDoVault(UsoDaChaveDoVault.CifrarEDecifrar)]
        public const string RepetidaEmOutraConstante = Repetida;

        [ChaveDoVault(UsoDaChaveDoVault.CifrarEDecifrar)]
        public const string ComDoisUsos = "teste-com-dois-usos";

        [ChaveDoVault(UsoDaChaveDoVault.CalcularHmac)]
        public const string ComDoisUsosNoHmac = ComDoisUsos;

        public const string SemMarca = "teste-sem-marca";
    }
}
