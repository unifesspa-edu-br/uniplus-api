namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using Wolverine;

using static ProcessoComHabilitacaoDeTeste;

using ICommandBus = Unifesspa.UniPlus.Application.Abstractions.Messaging.ICommandBus;

/// <summary>O processo com as bancas de uma análise na habilitação, as pessoas convocadas e o que o host encaminha. Pessoas fictícias.</summary>
internal sealed class ConvocadosParaAsBancasDeTeste(CascadingFixture fixture, ProcessoSeletivo processo)
{
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(60);
    private static readonly DateTimeOffset Designacao = new(2026, 1, 20, 12, 0, 0, TimeSpan.Zero);

    private int _chamadas;
    private Guid? _portaria;

    internal Guid ProcessoId => processo.Id;

    internal Guid[] Bancas { get; } = ProcessoComBancasNaHabilitacaoDeTeste.Bancas(processo);

    internal string RotaDoEncerramento(Guid banca) => RotaDaBanca(banca, "encerramento");

    /// <summary>Cadastra pela rota outra banca na análise da primeira, como a unidade, e a devolve ainda sem integrantes.</summary>
    internal async Task<Guid> CadastrarBancaAsync()
    {
        string conta = Guid.NewGuid().ToString();
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
            fixture.Factory.Services, conta, UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.BancasDesignar.Codigo);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = PedidoDeCadastro(conta);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("bancaId").GetGuid();
    }

    private HttpRequestMessage PedidoDeCadastro(string conta)
    {
        HttpRequestMessage pedido = new(HttpMethod.Post, new Uri(RotaDaBanca(Bancas[0], "bancas-cadastradas"), UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Content = JsonContent.Create(new { nome = "Banca cadastrada pela unidade" });
        return pedido;
    }

    private string RotaDaBanca(Guid banca, string final)
    {
        Guid fase = processo.CronogramaFases.Single(static fase => fase.OrganizadaEmChamadas).Id;
        Guid etapa = processo.Etapas.Single(etapa => etapa.Bancas.Any(daEtapa => daEtapa.Id == banca)).Id;
        return $"/api/selecao/processos-seletivos/{processo.Id}/fases/{fase}/etapas/{etapa}/bancas/{banca}/{final}";
    }

    internal static async Task<ConvocadosParaAsBancasDeTeste> CriarAsync(
        CascadingFixture fixture, string nome, int quantasBancas = 2, bool publicoPorResposta = false, bool entrevistaDeOutraUnidade = false,
        bool biopsicossocial = false)
    {
        ProcessoSeletivo processo = ProcessoComBancasNaHabilitacaoDeTeste.Montar(
            nome, quantasBancas, publicoPorResposta, entrevistaDeOutraUnidade, biopsicossocial);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        await PublicacaoDoProcessoDeTeste.PublicarEDivulgarAsync(escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>(), processo,
            relogio: CenarioDeInscricaoPublicada.DentroDoPeriodo, catalogo: CatalogoComAModalidadeDaConvocacao,
            dadosCalculados: DadosCalculadosComAModalidadeDaConvocacao);
        return new(fixture, processo);
    }

    /// <summary>Convoca novas inscrições numa só chamada, todas na ampla concorrência, com o formulário na situação informada.</summary>
    internal Task<List<EnvioAConferir>> ConvocarAsync(int quantas, SituacaoDoPreenchimento situacao = SituacaoDoPreenchimento.Enviado) => NoBancoAsync(async db =>
    {
        InscricaoRecord[] inscricoes = [.. Enumerable.Range(0, quantas)
            .Select(_ => ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(processo.Id, Designacao))];
        Guid versao = await VersaoAsync(db);
        foreach (InscricaoRecord inscricao in inscricoes) inscricao.VersaoFormularioId = versao;
        db.Inscricoes.AddRange(inscricoes);
        await db.SaveChangesAsync();
        IReadOnlyList<Guid> convocacoes = await ProcessoComHabilitacaoDeTeste.ConvocarAsync(
            db, processo, "AC", [.. inscricoes.Select(static inscricao => inscricao.Id)], numero: ++_chamadas);
        List<EnvioAConferir> convocados = [.. inscricoes.Zip(convocacoes, (inscricao, convocacao) => new EnvioAConferir(processo.Id, inscricao.Id, convocacao))];
        db.PreenchimentosDoFormulario.AddRange(convocados.Select(convocado => Preenchimento(convocado, situacao)));
        await db.SaveChangesAsync();
        return convocados;
    });

    internal Guid Entrevista => ProcessoComBancasNaHabilitacaoDeTeste.Entrevista(processo);

    /// <summary>Convoca a mesma inscrição numa chamada seguinte, com o formulário enviado.</summary>
    internal Task<EnvioAConferir> ConvocarNovamenteAsync(Guid inscricaoId) => NoBancoAsync(async db =>
    {
        IReadOnlyList<Guid> convocacoes = await ProcessoComHabilitacaoDeTeste.ConvocarAsync(
            db, processo, "AC", [inscricaoId], numero: ++_chamadas);
        EnvioAConferir convocado = new(processo.Id, inscricaoId, convocacoes.Single());
        db.PreenchimentosDoFormulario.Add(Preenchimento(convocado, SituacaoDoPreenchimento.Enviado));
        await db.SaveChangesAsync();
        return convocado;
    });

    /// <summary>A rota da chamada da convocação, dentro da fase dela.</summary>
    internal Task<string> RotaDaChamadaAsync(Guid convocacaoId) => NoBancoAsync(async db =>
    {
        Guid chamadaId = await db.Set<Unifesspa.UniPlus.Ingresso.Domain.Entities.Convocacao>().Where(c => c.Id == convocacaoId)
            .Select(static c => c.ChamadaId).SingleAsync();
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        Guid faseId = (await escopo.ServiceProvider.GetRequiredService<IUnidadeDaFaseNaVersaoVigente>()
                .DoProcessoAsync(processo.Id, CancellationToken.None))
            .Single(static fase => fase.Chave == FaseDaChamada).Id;
        return $"/api/selecao/processos-seletivos/{processo.Id}/fases/{faseId}/chamadas/{chamadaId}";
    });

    /// <summary>A rota do resumo dos cadastros de uma das bancas da etapa.</summary>
    internal async Task<string> RotaDoResumoAsync(Guid convocacaoId, Guid banca)
    {
        Guid etapa = processo.Etapas.Single(declarada => declarada.Bancas.Any(daEtapa => daEtapa.Id == banca)).Id;
        return $"{RotaDaFase(await RotaDaChamadaAsync(convocacaoId))}/etapas/{etapa}/bancas/{banca}/resumo-das-avaliacoes";
    }

    /// <summary>A rota da fase, sem a chamada.</summary>
    internal static string RotaDaFase(string rotaDaChamada) => rotaDaChamada[..rotaDaChamada.IndexOf("/chamadas/", StringComparison.Ordinal)];

    /// <summary>Retifica o edital com mais um formulário obrigatório na habilitação. As chamadas já publicadas seguem a versão anterior.</summary>
    internal Task RetificarComOutroObrigatorioAsync() => NoBancoAsync(db =>
    {
        ProcessoSeletivo retificado = ProcessoComBancasNaHabilitacaoDeTeste.Montar(nameof(RetificarComOutroObrigatorioAsync));
        retificado.DefinirFormularioSemConjuntoBasico("COMPLEMENTO_DA_HABILITACAO",
            retificado.CronogramaFases.Single(static fase => fase.OrganizadaEmChamadas).Id, obrigatorio: true);
        return PublicacaoDoProcessoDeTeste.GravarRetificacaoVigenteAPartirDeAsync(db, processo.Id, retificado,
            PublicacaoDoProcessoDeTeste.DadosDoEdital(), InicioDoEnvio, DadosCalculadosComAModalidadeDaConvocacao);
    });

    /// <summary>
    /// Retifica o edital com mais uma banca de heteroidentificação e a devolve. As bancas mantidas conservam o identificador, e as
    /// chamadas já publicadas seguem a versão anterior.
    /// </summary>
    internal Task<Guid> RetificarComMaisUmaBancaAsync() => NoBancoAsync(async db =>
    {
        ProcessoSeletivo retificado = (await ProcessoSeletivoRepositoryDeTeste.Criar(db).ObterComConfiguracaoAsync(processo.Id))!;
        BancaDaEtapa incluida = ProcessoComBancasNaHabilitacaoDeTeste.IncluirBanca(retificado);
        await GravarBancaAsync(db, retificado, incluida);
        await PublicacaoDoProcessoDeTeste.GravarRetificacaoVigenteAPartirDeAsync(db, processo.Id, retificado,
            PublicacaoDoProcessoDeTeste.DadosDoEdital(), InicioDoEnvio, DadosCalculadosComAModalidadeDaConvocacao);
        return incluida.Id;
    });

    /// <summary>Retifica o edital e passa as bancas da análise a outra unidade. As chamadas já publicadas seguem a versão anterior.</summary>
    internal Task<int> RetificarAUnidadeDasBancasAsync(UnidadeResponsavelSnapshot unidade) => NoBancoAsync(async db =>
    {
        ProcessoSeletivo retificado = (await ProcessoSeletivoRepositoryDeTeste.Criar(db).ObterComConfiguracaoAsync(processo.Id))!;
        retificado.Etapas.Single(etapa => etapa.Bancas.Any(banca => banca.Id == Bancas[0])).DefinirUnidadeDasBancas(unidade);
        int gravadas = await db.SaveChangesAsync();
        await PublicacaoDoProcessoDeTeste.GravarRetificacaoVigenteAPartirDeAsync(db, processo.Id, retificado,
            PublicacaoDoProcessoDeTeste.DadosDoEdital(), InicioDoEnvio, DadosCalculadosComAModalidadeDaConvocacao);
        return gravadas;
    });

    private async Task GravarBancaAsync(UniPlusDbContext db, ProcessoSeletivo retificado, BancaDaEtapa incluida)
    {
        // O banco confere, no fim da transação, se a banca e a declaração dela na etapa foram gravadas juntas.
        await using IDbContextTransaction transacao = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.bancas (id, processo_seletivo_id, chave_local, lugar, filtro_de_modalidades_declarado)
            SELECT {incluida.Id}, processo_seletivo_id, {incluida.Chave.Valor}, lugar, false FROM selecao.bancas WHERE id = {Bancas[0]}
            """);
        await db.Entry(retificado).Collection(static p => p.IdentidadesDasBancas).Query().LoadAsync();
        PublicoDasEtapasDeTeste.DeclararBancas(retificado);
        await db.SaveChangesAsync();
        await transacao.CommitAsync();
    }

    /// <summary>Designa à banca a presidência, que é a única titular exigida: ela fica pronta.</summary>
    internal Task DesignarAsync(Guid banca, PessoaDaBanca? presidencia = null) => DesignarAsync(DesignacaoNaBanca.Criar(
        banca, presidencia ?? new("emissor", $"presidencia-{banca:N}"), TitularidadeNaBanca.Titular, FuncaoNaBanca.Presidencia,
        Designacao));

    /// <summary>Designa e grava a designação informada.</summary>
    /// <param name="designacao">A designação, ainda em montagem.</param>
    /// <param name="revogadaEm">O instante em que ela é revogada, quando é.</param>
    internal Task DesignarAsync(DesignacaoNaBanca designacao, DateTimeOffset? revogadaEm = null) => NoBancoAsync(async db =>
    {
        if (_portaria is null)
        {
            PortariaDeDesignacao portaria = PortariaDeDesignacao.Criar(processo.Id, "1").Value!;
            db.Set<PortariaDeDesignacao>().Add(portaria);
            _portaria = portaria.Id;
        }

        PessoaDaBanca autora = new("emissor", "autora");
        designacao.Designar(_portaria.Value, await VersaoAsync(db), autora, Designacao);
        if (revogadaEm is { } instante) designacao.Revogar(autora, instante);
        db.Add(designacao);
        return await db.SaveChangesAsync();
    });

    /// <summary>Registra a primeira definição do modo da análise que as bancas fazem.</summary>
    internal Task DefinirModoAsync(FormaDeEncaminhamento forma) => NoBancoAsync(db =>
    {
        db.FormasDeEncaminhamento.Add(DefinicaoDaFormaDeEncaminhamento.Registrar(
            processo.Id, Bancas[0], FormaEmVigor.SemDefinicao, forma, new("emissor", "unidade"), Designacao));
        return db.SaveChangesAsync();
    });

    /// <summary>O pedido de encaminhamento, consumido pelo host na própria chamada.</summary>
    internal async Task EncaminharAsync(EnvioAConferir convocado)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<IMessageBus>()
            .InvokeAsync(new EncaminharConvocacaoAsBancas(convocado.ProcessoSeletivoId, convocado.InscricaoId, convocado.ConvocacaoId));
    }

    /// <summary>Confere todas as páginas, como a rotina.</summary>
    internal async Task ConferirPendentesAsync()
    {
        Guid? ultima = null;
        do
        {
            await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
            ultima = (await escopo.ServiceProvider.GetRequiredService<ICommandBus>()
                .Send(new ConferirEncaminhamentosPendentesCommand(ultima))).UltimaConvocacaoId;
        }
        while (ultima is not null);
    }

    /// <summary>Os encaminhamentos das convocações, na ordem em que foram gravados.</summary>
    internal Task<List<EncaminhamentoDaConvocacao>> EncaminhamentosAsync(params Guid[] convocacoes) => NoBancoAsync(db =>
        db.EncaminhamentosDaConvocacao.AsNoTracking().Where(e => convocacoes.Contains(e.ConvocacaoId))
            .OrderBy(static e => e.EncaminhadaEm).ThenBy(static e => e.Id).ToListAsync());

    /// <summary>Espera o host consumir da fila o pedido de cada convocação.</summary>
    internal async Task<List<EncaminhamentoDaConvocacao>> AguardarEncaminhamentosAsync(params Guid[] convocacoes)
    {
        await EsperaPorCondicao.AguardarAsync(async _ => (await EncaminhamentosAsync(convocacoes)).Count >= convocacoes.Length, Limite,
            () => Task.FromResult($"Nem toda convocação foi encaminhada em {Limite}."));
        return await EncaminhamentosAsync(convocacoes);
    }

    internal async Task<T> NoBancoAsync<T>(Func<UniPlusDbContext, Task<T>> operacao)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await operacao(escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>());
    }

    private Task<Guid> VersaoAsync(UniPlusDbContext db) =>
        db.Set<VersaoConfiguracao>().Where(versao => versao.ProcessoSeletivoId == processo.Id)
            .OrderByDescending(static versao => versao.NumeroVersao).Select(static versao => versao.Id).FirstAsync();

    private static PreenchimentoDoFormularioRecord Preenchimento(EnvioAConferir convocado, SituacaoDoPreenchimento situacao) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = convocado.InscricaoId,
        FormularioCodigo = FormulariosDoProcessoDeTeste.Habilitacao,
        FaseChave = FaseDaChamada,
        VersaoConfiguracaoId = Guid.CreateVersion7(),
        Motivo = MotivoDoPreenchimento.Formulario,
        ConvocacaoId = convocado.ConvocacaoId,
        ModalidadeCodigo = "AC",
        ModalidadeNome = "Ampla concorrência",
        Situacao = situacao,
        EnviadoEm = situacao == SituacaoDoPreenchimento.Enviado ? InicioDoEnvio : null,
        CreatedAt = InicioDoEnvio,
    };
}
