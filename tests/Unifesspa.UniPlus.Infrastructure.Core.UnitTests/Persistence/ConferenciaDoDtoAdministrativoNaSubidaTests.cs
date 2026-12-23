namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Persistence;

using System.Reflection;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Persistence.Apoio;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

// Cada módulo inclui os seus DTOs administrativos numa conferência só, feita quando a aplicação sobe (ADR-0153).
public sealed class ConferenciaDoDtoAdministrativoNaSubidaTests
{
    [Fact(DisplayName = "Dois módulos registrados geram um só serviço de subida")]
    public void Registrar_DoisModulos_UmSoServico()
    {
        using ServiceProvider servicos = Servicos(typeof(DtoConforme), typeof(OutroDtoConforme));

        servicos.GetServices<IHostedService>().Should().ContainSingle()
            .Which.Should().BeOfType<ConferenciaDoDtoAdministrativoNaSubida>();
    }

    [Fact(DisplayName = "Com os DTOs dos dois módulos conformes, a aplicação sobe")]
    public async Task Subir_DoisModulosConformes_NaoLanca()
    {
        using ServiceProvider servicos = Servicos(typeof(DtoConforme), typeof(OutroDtoConforme));

        await FluentActions.Awaiting(() => SubirAsync(servicos)).Should().NotThrowAsync();
    }

    [Theory(DisplayName = "A violação no DTO de um só módulo, seja qual for, impede a subida")]
    [InlineData(typeof(DtoComFonteInexistente), typeof(DtoConforme))]
    [InlineData(typeof(DtoConforme), typeof(DtoComFonteInexistente))]
    public async Task Subir_ViolacaoEmUmModulo_Lanca(Type doPrimeiro, Type doSegundo)
    {
        using ServiceProvider servicos = Servicos(doPrimeiro, doSegundo);

        await FluentActions.Awaiting(() => SubirAsync(servicos)).Should().ThrowAsync<InvalidOperationException>()
            .WithMessage($"*{nameof(DtoComFonteInexistente)}.{nameof(DtoComFonteInexistente.Valor)}*");
    }

    [Fact(DisplayName = "As violações dos dois módulos saem juntas na mesma recusa")]
    public async Task Subir_ViolacaoNosDoisModulos_NomeiaAsDuas()
    {
        using ServiceProvider servicos = Servicos(typeof(DtoComFonteInexistente), typeof(OutroDtoComFonteInexistente));

        await FluentActions.Awaiting(() => SubirAsync(servicos)).Should().ThrowAsync<InvalidOperationException>()
            .WithMessage($"*: {nameof(DtoComFonteInexistente)}.*{nameof(OutroDtoComFonteInexistente)}.*");
    }

    private static ServiceProvider Servicos(Type doPrimeiro, Type doSegundo) =>
        new ServiceCollection()
            .AddScoped<UniPlusDbContext>(_ => ContextoDeTeste.Criar(new ModuloDeTeste<EntidadeDoModuloA>("modulo_a")))
            .AddConferenciaDoDtoAdministrativo(new ProjetoDeTeste(doPrimeiro))
            .AddConferenciaDoDtoAdministrativo(new ProjetoDeTeste(doSegundo))
            .BuildServiceProvider();

    private static async Task SubirAsync(ServiceProvider servicos)
    {
        foreach (IHostedService servico in servicos.GetServices<IHostedService>())
        {
            await servico.StartAsync(CancellationToken.None);
        }
    }

    // Faz o papel do projeto de um módulo, com os DTOs que o teste escolhe.
    private sealed class ProjetoDeTeste(params Type[] tipos) : Assembly
    {
        public override Type[] GetExportedTypes() => tipos;
    }

    private sealed record DtoConforme([property: ProtegidoComo(ClassificacaoDeProtecao.Interno)] string Valor);

    private sealed record OutroDtoConforme([property: ProtegidoComo(ClassificacaoDeProtecao.Pessoal)] string Valor);

    private sealed record DtoComFonteInexistente(
        [property: ProtegidoComo(ClassificacaoDeProtecao.Interno, Fonte = "modulo_a.tabela_inexistente.valor")] string Valor);

    private sealed record OutroDtoComFonteInexistente(
        [property: ProtegidoComo(ClassificacaoDeProtecao.Interno, Fonte = "modulo_b.tabela_inexistente.valor")] string Valor);
}
