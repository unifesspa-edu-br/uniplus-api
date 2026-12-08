namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Idempotency;

using AwesomeAssertions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;

public sealed class PrazosDaIdempotenciaTests
{
    [Theory(DisplayName = "Os prazos da operação, da cifra e da recuperação precisam ser positivos")]
    [InlineData("PrazoDaOperacao", "00:00:00")]
    [InlineData("PrazoDaOperacao", "-00:00:01")]
    [InlineData("PrazoDaCifra", "00:00:00")]
    [InlineData("PrazoDaCifra", "-00:00:01")]
    [InlineData("PrazoDeRecuperacao", "00:00:00")]
    [InlineData("PrazoDeRecuperacao", "-00:00:01")]
    [InlineData("PrazoDeRecuperacao", "1.00:00:01")]
    public void Opcoes_PrazoNaoPositivo_RecusaConfiguracao(string nome, string valor)
    {
        IConfiguration configuracao = new ConfigurationBuilder()
            .AddInMemoryCollection([new($"{IdempotencyOptions.SectionName}:{nome}", valor)]).Build();
        ServiceCollection services = new();
        services.AddIdempotency(configuracao);
        using ServiceProvider provedor = services.BuildServiceProvider();
        Action obter = () => _ = provedor.GetRequiredService<IOptions<IdempotencyOptions>>().Value;
        obter.Should().Throw<OptionsValidationException>();
    }

    [Fact(DisplayName = "Os prazos padrão são cinco minutos para a operação, dois para a recuperação e dez segundos para a cifra")]
    public void Opcoes_SemConfiguracao_UsaPrazosPadrao()
    {
        IdempotencyOptions opcoes = new();
        opcoes.PrazoDaOperacao.Should().Be(TimeSpan.FromMinutes(5));
        opcoes.PrazoDeRecuperacao.Should().Be(TimeSpan.FromMinutes(2));
        opcoes.PrazoDaCifra.Should().Be(TimeSpan.FromSeconds(10));
    }
}
