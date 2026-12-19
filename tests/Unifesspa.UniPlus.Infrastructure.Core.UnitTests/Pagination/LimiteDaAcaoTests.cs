namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Pagination;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Pagination;

using static CursorBinderTestSupport;

public sealed class LimiteDaAcaoTests
{
    [Fact]
    public async Task ReadOrRejectAsync_LimiteDaAcaoAceito_RetornaPagina()
    {
        PageRequest? pagina = await LerAsync("?limit=1000", new FromCursorAttribute("editais") { LimiteMaximo = 1000 });
        pagina!.Limit.Should().Be(1000);
    }

    [Theory]
    [InlineData(1001, 1000)]
    [InlineData(101, 0)]
    public async Task ReadOrRejectAsync_LimiteAcimaDoMaximo_Recusa(int pedido, int maximo)
    {
        FromCursorAttribute atributo = maximo == 0 ? new("editais") : new("editais") { LimiteMaximo = maximo };
        ServiceProvider servicos = CreateCursorServices().BuildServiceProvider();
        DefaultModelBindingContext contexto = CreateContext(servicos, $"?limit={pedido}");
        PageRequestReader leitor = new(contexto, atributo, servicos.GetRequiredService<CursorEncoder>(), new CursorPaginationOptions());
        (await leitor.ReadOrRejectAsync()).Should().BeNull();
        AssertRejection(contexto, CursorBindingErrorCodes.LimitInvalido, $"O parâmetro 'limit' deve estar entre 1 e {(maximo == 0 ? 100 : maximo)}.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void LimiteMaximo_ValorInvalido_Lanca(int valor)
    {
        Action criar = () => _ = new FromCursorAttribute("editais") { LimiteMaximo = valor };
        criar.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Construtor_MaximoDaAcaoMenorQueMinimoGlobal_RecusaConfiguracao()
    {
        ServiceProvider servicos = CreateCursorServices().BuildServiceProvider();
        DefaultModelBindingContext contexto = CreateContext(servicos, "");
        FromCursorAttribute atributo = new("editais") { LimiteMaximo = 5 };
        CursorPaginationOptions opcoes = new() { LimitMin = 6 };
        Action criar = () => _ = new PageRequestReader(contexto, atributo, servicos.GetRequiredService<CursorEncoder>(), opcoes);
        criar.Should().Throw<InvalidOperationException>().WithMessage("*máximo da ação (5)*mínimo global (6)*");
    }

    [Fact]
    public async Task ReadOrRejectAsync_SemLimite_PreservaPadraoGlobalMesmoMaiorQueMaximoDaAcao()
    {
        PageRequest? pagina = await LerAsync("", new FromCursorAttribute("editais") { LimiteMaximo = 10 });
        pagina!.Limit.Should().Be(20);
    }

    [Theory]
    [InlineData(1001, 1000)]
    [InlineData(101, 0)]
    public async Task ReadOrRejectAsync_LimiteExcedido_ProduzResposta422(int pedido, int maximo)
    {
        ServiceCollection servicos = CreateCursorServices();
        IConfiguration configuracao = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ProblemType:BaseUri"] = "https://exemplo.invalid/erros/",
        }).Build();
        servicos.AddDomainErrorMapper(configuracao);
        servicos.AddCursorPagination(configuracao);
        using ServiceProvider provedor = servicos.BuildServiceProvider();
        DefaultModelBindingContext contexto = CreateContext(provedor, $"?limit={pedido}");
        FromCursorAttribute atributo = maximo == 0 ? new("editais") : new("editais") { LimiteMaximo = maximo };
        PageRequestReader leitor = new(contexto, atributo, provedor.GetRequiredService<CursorEncoder>(), new CursorPaginationOptions());
        await leitor.ReadOrRejectAsync();
        ObjectResult resposta = CursorPaginationProblemFactory.TryBuild(contexto.ActionContext).Should().BeOfType<ObjectResult>().Subject;
        resposta.StatusCode.Should().Be(422);
    }

    [Fact]
    public async Task ReadOrRejectAsync_CursorComLimiteDaAcao_PreservaLimite()
    {
        ServiceProvider servicos = CreateCursorServices().BuildServiceProvider();
        string cursor = await EncodeAsync(servicos, ValidPayload() with { Limit = 1000 });
        PageRequest? pagina = await LerAsync(QueryWithCursor(cursor), new FromCursorAttribute("editais") { LimiteMaximo = 1000 }, servicos);
        pagina!.Limit.Should().Be(1000);
    }

    private static Task<PageRequest?> LerAsync(string consulta, FromCursorAttribute atributo, ServiceProvider? servicos = null)
    {
        servicos ??= CreateCursorServices().BuildServiceProvider();
        DefaultModelBindingContext contexto = CreateContext(servicos, consulta);
        PageRequestReader leitor = new(contexto, atributo, servicos.GetRequiredService<CursorEncoder>(), new CursorPaginationOptions());
        return leitor.ReadOrRejectAsync();
    }
}
