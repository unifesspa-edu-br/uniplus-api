namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Data.Common;
using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

/// <summary>Quem a lista das análises mostra em cada banca é quem está em exercício para analisar os cadastros dela.</summary>
[Collection(CascadingCollection.Name)]
public sealed class IntegrantesDasBancasEndpointTests(CascadingFixture fixture)
{
    private static readonly DateTimeOffset Agora = DateTimeOffset.UtcNow;
    private static readonly PessoaDaBanca Presidencia = Pessoa("Zilda");
    private static readonly PessoaDaBanca Vice = Pessoa("Davi");
    private static readonly PessoaDaBanca Suplente = Pessoa("Bruno");

    [Fact(DisplayName = "Durante a substituição, a vice vem como presidência e o suplente dela como vice, e são eles que analisam os cadastros")]
    public async Task Listar_VicePelaPresidenciaComSuplente_OsDoisEmExercicio()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento cenario = await CenarioDasFormasDeEncaminhamento.CriarAsync(fixture, cliente);
        await ComporAsync(cenario, comSuplente: true);

        (await IntegrantesAsync(cenario)).Should().Equal(("Davi", "PRESIDENCIA"), ("Bruno", "VICE_PRESIDENCIA"));
        (await AnalisamAsync(cenario, Presidencia, Vice, Suplente)).Should().Equal(false, true, true);
    }

    [Fact(DisplayName = "Sem ninguém no lugar dela, a vice que exerce a presidência aparece uma só vez")]
    public async Task Listar_VicePelaPresidenciaSemSuplente_UmaVez()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento cenario = await CenarioDasFormasDeEncaminhamento.CriarAsync(fixture, cliente);
        await ComporAsync(cenario, comSuplente: false);

        (await IntegrantesAsync(cenario)).Should().Equal(("Davi", "PRESIDENCIA"));
        (await AnalisamAsync(cenario, Presidencia, Vice, Suplente)).Should().Equal(false, true, false);
    }

    [Fact(DisplayName = "Mostrar doze bancas de análise faz as mesmas consultas à composição que mostrar duas")]
    public async Task Listar_MaisBancas_NaoAumentaAsConsultas()
    {
        ContadorDeLeiturasDaComposicao contador = new();
        await using WebApplicationFactory<Unifesspa.UniPlus.Host.HostAssemblyMarker> host = fixture.Factory.WithWebHostBuilder(
            builder => builder.ConfigureTestServices(servicos => servicos.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(contador))));
        using HttpClient cliente = host.CreateClient();

        int comDuas = await LeiturasAsync(cliente, contador, documentais: 2);
        int comDoze = await LeiturasAsync(cliente, contador, documentais: 12);

        comDuas.Should().BePositive();
        comDoze.Should().Be(comDuas);
    }

    // Quantas vezes a lista lê a composição, com um titular em cada banca de análise documental.
    private async Task<int> LeiturasAsync(HttpClient cliente, ContadorDeLeiturasDaComposicao contador, int documentais)
    {
        CenarioDasFormasDeEncaminhamento cenario = await CenarioDasFormasDeEncaminhamento.CriarAsync(fixture, cliente, documentais: documentais);
        await DesignarUmaPessoaPorDocumentalAsync(cenario);
        string conta = await cenario.ContaComAsync(PermissaoSelecao.BancasConsultar);
        contador.Reiniciar();
        using JsonDocument lista = await ListaAsync(cenario, conta);
        int leituras = contador.Leituras;
        Bancas(lista).Count(static banca => banca.GetProperty("integrantes").GetArrayLength() == 1).Should().Be(documentais);
        return leituras;
    }

    private static async Task DesignarUmaPessoaPorDocumentalAsync(CenarioDasFormasDeEncaminhamento cenario)
    {
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        (Guid portaria, Guid versao) = await PortariaEVersaoAsync(contexto, cenario.ProcessoId, Pessoa("Zilda"));
        Guid[] bancas = await contexto.Set<BancaRequerida>().Where(banca => banca.FaseCronogramaId == cenario.FaseId
            && banca.Tipo.Codigo == TipoDeBanca.AnaliseDocumental).Select(static banca => banca.Id).ToArrayAsync();
        contexto.AddRange(bancas.Select(banca =>
            Designada((banca, portaria, versao), Pessoa("Zilda"), TitularidadeNaBanca.Titular, FuncaoNaBanca.Presidencia)));
        await contexto.SaveChangesAsync();
    }

    // A vice substitui a presidência agora e, se pedido, o suplente substitui a vice no mesmo período.
    private static async Task ComporAsync(CenarioDasFormasDeEncaminhamento cenario, bool comSuplente)
    {
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        (Guid portaria, Guid versao) = await PortariaEVersaoAsync(contexto, cenario.ProcessoId, Presidencia, Vice, Suplente);
        (Guid, Guid, Guid) banca = (cenario.PrimeiraDocumental, portaria, versao);
        DesignacaoNaBanca presidencia = Designada(banca, Presidencia, TitularidadeNaBanca.Titular, FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca vice = Designada(banca, Vice, TitularidadeNaBanca.Titular, FuncaoNaBanca.VicePresidencia);
        DesignacaoNaBanca suplente = Designada(banca, Suplente, TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante);
        contexto.AddRange(presidencia, vice, suplente, Substituicao(presidencia, vice));
        if (comSuplente) contexto.Add(Substituicao(vice, suplente));
        await contexto.SaveChangesAsync();
    }

    private static async Task<(Guid Portaria, Guid Versao)> PortariaEVersaoAsync(
        UniPlusDbContext contexto, Guid processoId, params PessoaDaBanca[] pessoas)
    {
        Guid[] analises = await contexto.Set<IdentidadeDaBanca>().Where(banca => banca.ProcessoSeletivoId == processoId)
            .Select(static banca => banca.Id).ToArrayAsync();
        PortariaDeDesignacao portaria = await PortariasNoBancoDeTeste.CadastrarAsync(contexto, processoId, "1", analises);
        foreach (PessoaDaBanca pessoa in pessoas)
        {
            await PortariasNoBancoDeTeste.IncluirAsync(contexto, portaria.Id, pessoa);
        }

        return (portaria.Id, await contexto.VersoesConfiguracao.Where(item => item.ProcessoSeletivoId == processoId).Select(static item => item.Id).SingleAsync());
    }

    private static DesignacaoNaBanca Designada(
        (Guid Id, Guid Portaria, Guid Versao) banca, PessoaDaBanca pessoa, TitularidadeNaBanca titularidade, FuncaoNaBanca funcao)
    {
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(banca.Id, pessoa, titularidade, funcao, Agora.AddDays(-30), null);
        designacao.Designar(banca.Portaria, banca.Versao, Presidencia, Agora.AddDays(-30));
        return designacao;
    }

    private static SubstituicaoNaBanca Substituicao(DesignacaoNaBanca substituida, DesignacaoNaBanca substituta) =>
        SubstituicaoNaBanca.Criar(substituida.BancaId, substituida.Id, substituta.Id, PeriodoDaSubstituicao.Criar(Agora.AddDays(-1), Agora.AddDays(1)),
            Presidencia, TextoSensivelCifrado.Reidratar([1, 2, 3]), Agora.AddDays(-2));

    private static async Task<(string?, string?)[]> IntegrantesAsync(CenarioDasFormasDeEncaminhamento cenario)
    {
        using JsonDocument lista = await ListaAsync(cenario, await cenario.ContaComAsync(PermissaoSelecao.BancasConsultar));
        JsonElement banca = Bancas(lista).Single(banca => banca.GetProperty("bancaId").GetGuid() == cenario.PrimeiraDocumental);
        return [.. banca.GetProperty("integrantes").EnumerateArray().Select(static integrante =>
            (integrante.GetProperty("nome").GetString(), integrante.GetProperty("funcao").GetProperty("codigo").GetString()))];
    }

    private static async Task<JsonDocument> ListaAsync(CenarioDasFormasDeEncaminhamento cenario, string conta)
    {
        using HttpResponseMessage resposta = await cenario.ConsultarAsync(cenario.RotaDaLista, conta);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        return JsonDocument.Parse(corpo);
    }

    private static IEnumerable<JsonElement> Bancas(JsonDocument lista) => lista.RootElement.GetProperty("analises").EnumerateArray()
        .SelectMany(static analise => analise.GetProperty("bancas").EnumerateArray());

    private static async Task<bool[]> AnalisamAsync(CenarioDasFormasDeEncaminhamento cenario, params PessoaDaBanca[] pessoas)
    {
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        DesignacoesDeQuemAvaliaRepository designacoes = new(contexto, Options.Create(new TravaDoProcessoOptions()));
        List<bool> analisam = [];
        foreach (PessoaDaBanca pessoa in pessoas)
        {
            analisam.Add(await designacoes.ObterEmExercicioAsync(cenario.PrimeiraDocumental, pessoa, Agora, CancellationToken.None) is not null);
        }

        return [.. analisam];
    }

    private static PessoaDaBanca Pessoa(string nome) => new("emissor", $"conta-ficticia-{nome}", nome);

    /// <summary>Conta as consultas às bancas, inclusive as declaradas na fase e na etapa, às designações e às substituições.</summary>
    private sealed class ContadorDeLeiturasDaComposicao : DbCommandInterceptor
    {
        private int _leituras;

        public int Leituras => Volatile.Read(ref _leituras);

        public void Reiniciar() => Volatile.Write(ref _leituras, 0);

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("_na_banca", StringComparison.Ordinal) || command.CommandText.Contains("selecao.bancas", StringComparison.Ordinal))
            {
                Interlocked.Increment(ref _leituras);
            }

            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
