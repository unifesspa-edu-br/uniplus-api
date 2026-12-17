namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CorpoDoCronogramaComMarca;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.FaseDoCronogramaPublicavelDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class AssinantesNaPublicacaoPeloEndpointTests(CascadingFixture fixture)
{
    private const string Conta = "conta-ficticia-teste";
    private const string Fase = "ENSALAMENTO";

    [Theory]
    [InlineData("repetido", 1, false, true, true)]
    [InlineData("nao_cadastrado", 0, false, false, false)]
    [InlineData("inativo", 0, false, false, true)]
    [InlineData("sem_aceite_vigente", 0, false, true, false)]
    [InlineData("sem_autoridade_pela_unidade_da_fase", 0, false, true, true)]
    [InlineData("hierarquia_com_ciclo", 0, true, true, true)]
    public async Task Publicar_CausaDosAssinantes_DevolveCampoEIdentificador(string causa, int posicao, bool ciclo, bool ativo, bool aceite)
    {
        ProcessoPublicavelComAMarca processo = await ProcessoPublicavelComAMarca.SemearAsync(fixture, "Assinantes", 1, CriarFase(causa == "repetido"));
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost(causa, ciclo, ativo, aceite);
        using HttpClient cliente = host.CreateClient();
        using HttpResponseMessage resposta = await processo.PublicarPeloClienteAsync(cliente);
        string corpo = await resposta.Content.ReadAsStringAsync();
        ErroDaRecusa erro = (await ErrosDaRecusaAsync(resposta)).Should().ContainSingle(e => e.Codigo == "uniplus.selecao.assinantes." + causa).Which;
        erro.Campo.Should().Be(ciclo ? "/cronograma/fases/1" : $"/cronograma/fases/1/assinantes/{posicao}");
        erro.Identificadores.Should().Equal(new ItemIdentificado("fases", Fase));
        corpo.Should().NotContain(Conta);
    }

    private WebApplicationFactory<HostAssemblyMarker> CriarHost(string causa, bool ciclo, bool ativo, bool aceite)
    {
        IAssinanteReader assinantes = Substitute.For<IAssinanteReader>();
        Guid unidade = UnidadesDeTeste.Ceps.OrigemId;
        Guid unidadeDaPessoa = causa == "sem_autoridade_pela_unidade_da_fase" ? Guid.NewGuid() : unidade;
        AssinanteView[] pessoas = causa == "nao_cadastrado" ? [] : [new(Conta, "Pessoa fictícia", unidadeDaPessoa, ativo, aceite)];
        assinantes.ListarPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns(pessoas);
        IUnidadeReader unidades = CriarLeitorDeUnidades(unidade, ciclo);
        return fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
        {
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton(assinantes));
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton(unidades));
        }));
    }

    private static IUnidadeReader CriarLeitorDeUnidades(Guid unidade, bool ciclo)
    {
        IUnidadeReader unidades = Substitute.For<IUnidadeReader>();
        UnidadeView ceps = new(unidade, "CEPS", "CEPS", "ceps", "Unidade fictícia", null, "ADMINISTRATIVA", false, ciclo ? unidade : null);
        unidades.ListarPorCodigosAsync(Arg.Is<IReadOnlyCollection<string>>(codigos => codigos.Contains("CEPS")), Arg.Any<CancellationToken>()).Returns([ceps]);
        unidades.ObterPorCodigoAsync("CEPS", Arg.Any<CancellationToken>()).Returns(ceps);
        unidades.ObterPorIdAsync(unidade, Arg.Any<CancellationToken>()).Returns(ceps);
        unidades.ObterPorIdSemCacheAsync(unidade, Arg.Any<CancellationToken>()).Returns(ceps);
        return unidades;
    }

    private static FaseCronograma CriarFase(bool repetida) => FaseCronograma.Criar(ChaveLocal.Criar("fase_ensalamento").Value!,
        OrigemNoEdital(Fase), new DecisoesDeCronogramaDaFase(2, new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 3, 10, 0, 0, 0, TimeSpan.Zero), UnidadesDeTeste.Ceps),
        new PublicacoesDaFase([], null), [], repetida ? [Conta, Conta] : [Conta]).Value!;
}
