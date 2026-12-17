namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authentication;

using AwesomeAssertions;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Infrastructure.Core.Authentication;

public sealed class ContasPorCpfRegistroTests
{
    private static readonly Kernel.Domain.ValueObjects.Cpf CpfConsultado = CpfDeTeste.Gerar("735918204");

    [Fact(DisplayName = "Sem endereço base a consulta fica desligada: o ambiente sobe e consultar lança a falha controlada")]
    public async Task AddContasPorCpf_SemEnderecoBase_ResolveConsultaQueFalha()
    {
        using CenarioDaConsultaDeConta cenario = CenarioDaConsultaDeConta.Criar([]);

        Func<Task> obter = () => cenario.Consulta.ObterAsync(CpfConsultado, CancellationToken.None);

        await obter.Should().ThrowAsync<ContasIndisponiveisException>();
        cenario.Rede.Requisicoes.Should().BeEmpty();
    }

    [Fact(DisplayName = "Com endereço base a consulta usa o Keycloak")]
    public void AddContasPorCpf_ComEnderecoBase_ResolveConsultaDoKeycloak()
    {
        using CenarioDaConsultaDeConta cenario = CenarioDaConsultaDeConta.Criar();

        cenario.Consulta.Should().BeOfType<ContasPorCpfNoKeycloak>();
    }

    [Fact(DisplayName = "Habilitada com opção ausente, as opções recusam todas as falhas de uma vez")]
    public void AddContasPorCpf_OpcaoAusente_RecusaTodasAsFalhas()
    {
        Dictionary<string, string?> opcoes = CenarioDaConsultaDeConta.OpcoesValidas();
        opcoes.Remove("ContasPorCpf:ClientSecret");
        opcoes.Remove("ContasPorCpf:TempoMaximoDeEsperaEmSegundos");
        using CenarioDaConsultaDeConta cenario = CenarioDaConsultaDeConta.Criar(opcoes);

        Func<IContasPorCpf> resolver = () => cenario.Consulta;

        OptionsValidationException falha = resolver.Should().Throw<OptionsValidationException>().Which;
        falha.Failures.Should().HaveCount(2);
    }
}
