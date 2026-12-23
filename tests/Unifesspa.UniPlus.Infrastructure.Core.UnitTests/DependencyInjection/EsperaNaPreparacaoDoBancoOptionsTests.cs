namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.DependencyInjection;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;

public sealed class EsperaNaPreparacaoDoBancoOptionsTests
{
    private const string PorTabelaEmUso = "UniPlus:Migrations:EsperaMaximaPorTabelaEmUso";

    private const string PorOutraInstancia = "UniPlus:Migrations:EsperaMaximaPorOutraInstancia";

    [Fact(DisplayName = "Sem configuração, a preparação do banco espera um segundo por tabela em uso")]
    public void Opcoes_SemConfiguracao_EsperaUmSegundo() => Ler(null).EsperaPorTabelaEmUsoEmMilissegundos.Should().Be(1000);

    [Theory(DisplayName = "O prazo configurado vale quando é maior que zero e de no máximo cinco segundos")]
    [InlineData("00:00:00.250", 250)]
    [InlineData("00:00:05", 5000)]
    public void Opcoes_PrazoDentroDoLimite_Vale(string configurado, long milissegundos) =>
        Ler(configurado).EsperaPorTabelaEmUsoEmMilissegundos.Should().Be(milissegundos);

    [Theory(DisplayName = "O prazo zerado, negativo ou acima de cinco segundos é recusado")]
    [InlineData("00:00:00")]
    [InlineData("-00:00:01")]
    [InlineData("00:00:05.001")]
    public void Opcoes_PrazoForaDoLimite_Recusa(string configurado)
    {
        Action ler = () => Ler(configurado);

        ler.Should().Throw<OptionsValidationException>().Which.Failures.Should().ContainSingle().Which.Should().Contain(PorTabelaEmUso);
    }

    [Fact(DisplayName = "Sem configuração, a preparação do banco espera quatro minutos por outra instância")]
    public void Opcoes_SemConfiguracao_EsperaQuatroMinutosPorOutraInstancia() =>
        Ler(null).EsperaMaximaPorOutraInstancia.Should().Be(TimeSpan.FromMinutes(4));

    [Fact(DisplayName = "O prazo por outra instância aceita até nove minutos")]
    public void Opcoes_PrazoPorOutraInstanciaNoLimite_Vale() =>
        Ler("00:09:00", PorOutraInstancia).EsperaPorOutraInstanciaEmMilissegundos.Should().Be(540_000);

    [Theory(DisplayName = "O prazo por outra instância zerado, negativo ou acima de nove minutos é recusado, e só ele é citado")]
    [InlineData("00:00:00")]
    [InlineData("-00:00:01")]
    [InlineData("00:09:00.001")]
    public void Opcoes_PrazoPorOutraInstanciaForaDoLimite_Recusa(string configurado)
    {
        Action ler = () => Ler(configurado, PorOutraInstancia);

        ler.Should().Throw<OptionsValidationException>().Which.Failures.Should().ContainSingle().Which.Should().Contain(PorOutraInstancia);
    }

    private static EsperaNaPreparacaoDoBancoOptions Ler(string? configurado, string opcao = PorTabelaEmUso)
    {
        IConfiguration configuracao = new ConfigurationBuilder()
            .AddInMemoryCollection(configurado is null ? [] : [new(opcao, configurado)])
            .Build();
        ServiceCollection servicos = new();
        servicos.AddSingleton(configuracao);
        servicos.AddDbContextMigrationsOnStartup<ContextoDeTeste>([], static (_, _) => Task.CompletedTask);
        using ServiceProvider provedor = servicos.BuildServiceProvider();
        return provedor.GetRequiredService<IOptions<EsperaNaPreparacaoDoBancoOptions>>().Value;
    }

    private sealed class ContextoDeTeste(DbContextOptions<ContextoDeTeste> opcoes) : DbContext(opcoes);
}
