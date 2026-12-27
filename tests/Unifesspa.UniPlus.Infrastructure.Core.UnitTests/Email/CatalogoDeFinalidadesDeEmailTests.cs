namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Email;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Email;

public sealed class CatalogoDeFinalidadesDeEmailTests
{
    [Fact]
    public void Construtor_ModulosDistintos_ReuneFinalidades()
    {
        CatalogoDeFinalidadesDeEmail catalogo = new([new ModuloA(["a", "a"]), new ModuloB(["b", "A"])]);
        catalogo.Todas.Should().BeEquivalentTo("a", "b", "A");
        catalogo.Reconhece("a").Should().BeTrue();
        catalogo.Reconhece("B").Should().BeFalse();
    }

    [Fact]
    public void Construtor_UniaoVazia_Recusa()
    {
        Action criar = () => _ = new CatalogoDeFinalidadesDeEmail([new ModuloA([])]);
        criar.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void Construtor_FinalidadeEmBranco_RecusaSemExporCodigo(string? codigo)
    {
        Action criar = () => _ = new CatalogoDeFinalidadesDeEmail([new ModuloA([codigo!])]);
        criar.Should().Throw<InvalidOperationException>().Which.Message.Should().Be("Finalidade de e-mail em branco no módulo ModuloA.");
    }

    [Fact]
    public void Construtor_FinalidadeEmDoisModulos_RecusaSemExporCodigo()
    {
        Action criar = () => _ = new CatalogoDeFinalidadesDeEmail([new ModuloA(["a"]), new ModuloB(["a"])]);
        criar.Should().Throw<InvalidOperationException>().Which.Message.Should().Be("Finalidade de e-mail repetida no módulo ModuloB.");
    }

    [Fact]
    public void Reconhece_FinalidadeNula_DevolveFalso()
    {
        FinalidadesDeEmailDeTeste.Catalogo.Reconhece(null).Should().BeFalse();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StartAsync_ModuloEsperadoAusente_FalhaInformandoSomenteONome(bool registradoSemFinalidades)
    {
        IFinalidadesDeEmailDoModulo[] modulos = registradoSemFinalidades ? [new ModuloA(["a"]), new ModuloB([])] : [new ModuloA(["a"])];
        ConferenciaDasFinalidadesDeEmailNaSubida conferencia = new(new(modulos), modulos, Options.Create(new EmailEntregaOptions()), Options.Create(new EmailSmtpOptions()), NullLogger<ConferenciaDasFinalidadesDeEmailNaSubida>.Instance, new(["ModuloA", "ModuloB"]));

        Func<Task> iniciar = () => conferencia.StartAsync(CancellationToken.None);
        (await iniciar.Should().ThrowAsync<InvalidOperationException>()).Which.Message
            .Should().Be("Módulos sem contribuição de finalidades de e-mail: ModuloB.");
    }

    [Fact]
    public async Task StartAsync_TodosOsModulosEsperadosPresentes_Conclui()
    {
        IFinalidadesDeEmailDoModulo[] modulos = [new ModuloA(["a"]), new ModuloB(["b"])];
        ConferenciaDasFinalidadesDeEmailNaSubida conferencia = new(new(modulos), modulos, Options.Create(new EmailEntregaOptions()), Options.Create(new EmailSmtpOptions()), NullLogger<ConferenciaDasFinalidadesDeEmailNaSubida>.Instance, new(["ModuloA", "ModuloB"]));

        await conferencia.StartAsync(CancellationToken.None);
    }

    [Fact]
    public async Task StartAsync_SemListaDeModulosEsperados_Conclui()
    {
        IFinalidadesDeEmailDoModulo[] modulos = [new ModuloA(["a"])];
        ConferenciaDasFinalidadesDeEmailNaSubida conferencia = new(new(modulos), modulos, Options.Create(new EmailEntregaOptions()), Options.Create(new EmailSmtpOptions()), NullLogger<ConferenciaDasFinalidadesDeEmailNaSubida>.Instance);

        await conferencia.StartAsync(CancellationToken.None);
    }

    private sealed class ModuloA(IReadOnlyCollection<string> finalidades) : IFinalidadesDeEmailDoModulo
    {
        public string Modulo => "ModuloA";
        public IReadOnlyCollection<string> Finalidades => finalidades;
    }

    private sealed class ModuloB(IReadOnlyCollection<string> finalidades) : IFinalidadesDeEmailDoModulo
    {
        public string Modulo => "ModuloB";
        public IReadOnlyCollection<string> Finalidades => finalidades;
    }
}
