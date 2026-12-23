namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static LeituraPelaRotaDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class ListaDeCadastrosDaBancaEndpointTests(CascadingFixture fixture)
{
    private const string Tipo = "cadastro-da-banca";
    private static readonly string[] CamposDoCadastroLivre =
        ["avaliacaoId", "numeroInscricao", "modalidade", "chamada", "situacao", "atribuidaAMim", "reservado", "reservadoAMim"];

    [Fact]
    public async Task Listar_QuemAvalia_VeTodosOsDaBancaComONumeroEComQuemEstao()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        DesignacaoNaBanca minha = await leitura.HabilitarAsync();
        Guid disponivel = await leitura.Cenario.NovoCadastroAsync();
        Guid meu = await leitura.Cenario.NovoCadastroComAsync(minha);
        DesignacaoNaBanca outra = await leitura.DesignarOutraAsync();
        Guid deOutra = await leitura.Cenario.NovoCadastroComAsync(outra);

        JsonElement lista = await leitura.CorpoAsync(Lista, Tipo);

        lista.EnumerateArray().Select(Resumido).Should().BeEquivalentTo(
            [(disponivel, "DISPONIVEL", false), (meu, "EM_ANALISE", true), (deOutra, "EM_ANALISE", false)]);
        Item(lista, deOutra).GetProperty("atribuidaA").GetProperty("designacaoId").GetGuid().Should().Be(outra.Id);
        ConferirCadastroLivre(Item(lista, disponivel));
        Ids(await leitura.CorpoAsync($"{Lista}?atribuidaAMim=true", Tipo)).Should().Equal(meu);
    }

    [Theory]
    [InlineData(FuncaoNaBanca.Presidencia)]
    [InlineData(FuncaoNaBanca.VicePresidencia)]
    public async Task Listar_QuemConduz_VeTodosEComQuemEstao(FuncaoNaBanca funcao)
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        await leitura.HabilitarAsync(funcao);
        DesignacaoNaBanca outra = await leitura.DesignarOutraAsync("Integrante de teste");
        Guid deOutra = await leitura.Cenario.NovoCadastroComAsync(outra);
        Guid disponivel = await leitura.Cenario.NovoCadastroAsync();

        JsonElement lista = await leitura.CorpoAsync(Lista, Tipo);

        lista.EnumerateArray().Select(Resumido).Should().BeEquivalentTo([(deOutra, "EM_ANALISE", false), (disponivel, "DISPONIVEL", false)]);
        JsonElement atribuida = Item(lista, deOutra).GetProperty("atribuidaA");
        atribuida.GetProperty("designacaoId").GetGuid().Should().Be(outra.Id);
        atribuida.GetProperty("nome").GetString().Should().Be("Integrante de teste");
        Item(lista, disponivel).TryGetProperty("atribuidaA", out _).Should().BeFalse();
    }

    [Fact]
    public async Task Listar_Cadastro_TrazAModalidadeEAChamadaSemOsIdentificadoresInternos()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        await leitura.HabilitarAsync();
        EncaminhamentoDaConvocacao encaminhamento = await EncaminhamentoAsync(leitura, await leitura.Cenario.NovoCadastroAsync());

        JsonElement lista = await leitura.CorpoAsync(Lista, Tipo);

        JsonElement item = lista.EnumerateArray().Single();
        item.GetProperty("modalidade").GetProperty("codigo").GetString().Should().Be("AC");
        item.GetProperty("modalidade").GetProperty("nome").GetString().Should().Be("Ampla concorrência");
        item.GetProperty("chamada").GetProperty("id").GetGuid().Should().Be(encaminhamento.ChamadaId);
        item.GetProperty("chamada").GetProperty("numero").GetInt32().Should().Be(EncaminhamentosDeTeste.NumeroDaChamadaDeTeste.Valor);
        lista.GetRawText().Should().NotContain(encaminhamento.InscricaoId.ToString()).And.NotContain(encaminhamento.ConvocacaoId.ToString());
    }

    [Fact]
    public async Task Listar_FiltrosDeSituacaoEDeChamada_RestringemALista()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        Guid meu = await leitura.Cenario.NovoCadastroComAsync(await leitura.HabilitarAsync());
        Guid disponivel = await leitura.Cenario.NovoCadastroAsync();
        Guid chamada = (await EncaminhamentoAsync(leitura, disponivel)).ChamadaId;

        Ids(await leitura.CorpoAsync($"{Lista}?situacao=EM_ANALISE", Tipo)).Should().Equal(meu);
        Ids(await leitura.CorpoAsync($"{Lista}?chamadaId={chamada}", Tipo)).Should().Equal(disponivel);
        Ids(await leitura.CorpoAsync($"{Lista}?modalidade=AC", Tipo)).Should().BeEquivalentTo([meu, disponivel]);
        Ids(await leitura.CorpoAsync($"{Lista}?modalidade=LB_Q", Tipo)).Should().BeEmpty();
        Ids(await leitura.CorpoAsync($"{Lista}?situacao=EM_ANALISE&chamadaId={chamada}", Tipo)).Should().BeEmpty();
    }

    [Fact]
    public async Task Listar_SituacaoDesconhecida_Responde400NoCampo()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        await leitura.HabilitarAsync();

        using HttpResponseMessage resposta = await leitura.ObterAsync($"{Lista}?situacao=INEXISTENTE");

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta)).GetProperty("code").GetString()
            .Should().Be("uniplus.selecao.avaliacao.filtro_de_situacao_invalido");
    }

    [Fact]
    public async Task Listar_PaginaDeUm_ContinuaPeloCursorEInformaOTotal()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        await leitura.HabilitarAsync();
        Guid[] cadastros = [await leitura.Cenario.NovoCadastroAsync(), await leitura.Cenario.NovoCadastroAsync()];

        using HttpResponseMessage primeira = await leitura.ObterAsync($"{Lista}?limit=1&include_total=true");
        using HttpResponseMessage segunda = await leitura.ObterAsync(Lista + ProximaPagina(primeira).Query);

        primeira.Headers.GetValues("X-Total-Count").Should().Equal("2");
        Ids(await AssuncaoPelaRotaDeTeste.CorpoAsync(primeira)).Concat(Ids(await AssuncaoPelaRotaDeTeste.CorpoAsync(segunda)))
            .Should().BeEquivalentTo(cadastros);
    }

    [Fact]
    public async Task Listar_PaginaComCadastros_RegistraUmAcessoPorInscricaoMostrada()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        await leitura.HabilitarAsync();
        Guid[] mostradas =
        [
            (await EncaminhamentoAsync(leitura, await leitura.Cenario.NovoCadastroAsync())).InscricaoId,
            (await EncaminhamentoAsync(leitura, await leitura.Cenario.NovoCadastroAsync())).InscricaoId,
        ];

        await leitura.CorpoAsync(Lista, Tipo);

        Registros(leitura).Where(static registro => registro.ResourceTipo == ResourceTiposSelecao.Inscricao)
            .Select(static registro => registro.InscricaoId!.Value).Should().BeEquivalentTo(mostradas);
    }

    private IEnumerable<RegistroDecisaoAcesso> Registros(LeituraPelaRotaDeTeste leitura) =>
        fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(registro => registro.AtorContaId == leitura.Pessoa.Conta && registro.Permissao == PermissaoSelecao.AvaliacoesAvaliar.Codigo);

    private static async Task<EncaminhamentoDaConvocacao> EncaminhamentoAsync(LeituraPelaRotaDeTeste leitura, Guid cadastro)
    {
        Guid encaminhamento = (await leitura.Cenario.CadastroAsync(cadastro)).EncaminhamentoId;
        return await leitura.Cenario.Designacoes.Contexto.EncaminhamentosDaConvocacao.AsNoTracking().SingleAsync(registro => registro.Id == encaminhamento);
    }

    private static void ConferirCadastroLivre(JsonElement item)
    {
        Campos(item).Should().Equal(CamposDoCadastroLivre);
        item.GetProperty("numeroInscricao").GetString().Should().NotBeNullOrEmpty();
    }

    private static (Guid Id, string Situacao, bool Minha) Resumido(JsonElement item) =>
        (item.GetProperty("avaliacaoId").GetGuid(), item.GetProperty("situacao").GetString()!, item.GetProperty("atribuidaAMim").GetBoolean());

    private static Guid[] Ids(JsonElement lista) => [.. lista.EnumerateArray().Select(static item => item.GetProperty("avaliacaoId").GetGuid())];

    private static JsonElement Item(JsonElement lista, Guid cadastro) =>
        lista.EnumerateArray().Single(item => item.GetProperty("avaliacaoId").GetGuid() == cadastro);

    private static Uri ProximaPagina(HttpResponseMessage resposta)
    {
        string proxima = string.Join(",", resposta.Headers.GetValues("Link")).Split(',').Select(static parte => parte.Trim())
            .Single(static parte => parte.EndsWith("rel=\"next\"", StringComparison.Ordinal));
        int inicio = proxima.IndexOf('<', StringComparison.Ordinal) + 1;
        return new Uri(proxima[inicio..proxima.IndexOf('>', StringComparison.Ordinal)], UriKind.Absolute);
    }
}
