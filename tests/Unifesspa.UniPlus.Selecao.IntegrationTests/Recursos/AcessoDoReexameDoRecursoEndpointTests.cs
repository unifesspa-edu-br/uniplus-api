namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Monolito.TestSupport;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.ReexamePelaRotaDeTeste;

/// <summary>O registro de quem abre o reexame e os arquivos que ele deixa abrir.</summary>
[Collection(CascadingCollection.Name)]
public sealed class AcessoDoReexameDoRecursoEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Registro_DaConsultaEDoArquivo_GravaQuemAcessouAInscricaoEOArquivo()
    {
        await using ParecerPelaRotaDeTeste parecer = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await ComParecerAsync(parecer);
        RecursoComReenvio recurso = await RecursoComReenvioDeTeste.GravarAsync(fixture, parecer, cadastro);
        string avaliar = PermissaoSelecao.AvaliacoesAvaliar.Codigo;

        IReadOnlyList<RegistroDecisaoAcesso> daConsulta = await RegistradosPorAsync(parecer, Aberto(recurso));
        IReadOnlyList<RegistroDecisaoAcesso> doArquivo = await RegistradosPorAsync(parecer, Arquivo(recurso));

        await ConferirRespostasQueDispensaramIguaisAoCadastroAsync(parecer, cadastro, recurso);

        daConsulta.Should().Contain(registro => registro.InscricaoId == cadastro.InscricaoId && registro.Permissao == avaliar);
        doArquivo.Should().Contain(registro => registro.ResourceId == recurso.ArquivoId
            && registro.ResourceTipo == ResourceTiposSelecao.DocumentoDaInscricao);
    }

    private static async Task ConferirRespostasQueDispensaramIguaisAoCadastroAsync(
        ParecerPelaRotaDeTeste parecer, CadastroParaParecer cadastro, RecursoComReenvio recurso)
    {
        using HttpResponseMessage reexame = await parecer.Leitura.ObterAsync(Aberto(recurso));
        using HttpResponseMessage aberto = await parecer.Leitura.ObterAsync(LeituraPelaRotaDeTeste.Cadastro(cadastro.AvaliacaoId));
        reexame.StatusCode.Should().Be(HttpStatusCode.OK);
        aberto.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument corpoDoReexame = JsonDocument.Parse(await reexame.Content.ReadAsStringAsync());
        using JsonDocument corpoDoCadastro = JsonDocument.Parse(await aberto.Content.ReadAsStringAsync());
        bool presenteNoReexame = corpoDoReexame.RootElement.TryGetProperty("respostasQueDispensaram", out JsonElement respostasDoReexame);
        bool presenteNoCadastro = corpoDoCadastro.RootElement.TryGetProperty("respostasQueDispensaram", out JsonElement respostasDoCadastro);
        presenteNoReexame.Should().Be(presenteNoCadastro);
        if (presenteNoReexame) JsonElement.DeepEquals(respostasDoReexame, respostasDoCadastro).Should().BeTrue();
    }

    // Cada rota falha só no registro do que ela entrega: a lista e a consulta no da inscrição, a abertura no do arquivo.
    [Theory]
    [InlineData("lista")]
    [InlineData("consulta")]
    [InlineData("arquivo")]
    public async Task Registro_QueNaoGrava_Responde503SemODado(string rota)
    {
        await using ParecerPelaRotaDeTeste parecer = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await ComParecerAsync(parecer);
        RecursoComReenvio recurso = await RecursoComReenvioDeTeste.GravarAsync(fixture, parecer, cadastro);
        (string caminho, Func<RegistroDecisaoAcesso, bool> falhaEm) = Falha(rota, cadastro, recurso);

        await using WebApplicationFactory<HostAssemblyMarker> comFalha = HostQueFalhaNoRegistro(falhaEm);
        using HttpResponseMessage resposta = await ObterAsync(comFalha, parecer, caminho, parecer.Leitura.Pessoa.Conta);
        string corpo = await resposta.Content.ReadAsStringAsync();

        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, corpo);
        corpo.Should().Contain("uniplus.autorizacao.registro_de_acesso.falha_ao_gravar")
            .And.NotContain(recurso.ArquivoId.ToString()).And.NotContain("\"url\"").And.NotContain("\"itens\"");
    }

    [Fact]
    public async Task Arquivo_DeOutraInscricao_NaoAbrePeloReexame()
    {
        await using ParecerPelaRotaDeTeste parecer = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        RecursoComReenvio recurso = await RecursoComReenvioDeTeste.GravarAsync(fixture, parecer, await ComParecerAsync(parecer));
        RecursoComReenvio deOutra = await RecursoComReenvioDeTeste.GravarAsync(fixture, parecer, await ComParecerAsync(parecer));

        using HttpResponseMessage resposta = await parecer.Leitura.ObterAsync(Arquivo(recurso, deOutra.ArquivoId));

        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(
            resposta, HttpStatusCode.NotFound, "uniplus.selecao.documento_da_inscricao.arquivo_nao_encontrado");
    }

    [Fact]
    public async Task Arquivo_DeVersaoAnteriorDoRecurso_NaoAbreNemEntraNaConclusao()
    {
        await using ParecerPelaRotaDeTeste parecer = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await ComParecerAsync(parecer);
        RecursoComReenvio anterior = await RecursoComReenvioDeTeste.GravarAsync(fixture, parecer, cadastro);
        Guid atual = await RecursoComReenvioDeTeste.SubstituirArquivoAsync(fixture, parecer, cadastro, anterior);

        using HttpResponseMessage doAnterior = await parecer.Leitura.ObterAsync(Arquivo(anterior));
        using HttpResponseMessage doAtual = await parecer.Leitura.ObterAsync(Arquivo(anterior, atual));
        using HttpResponseMessage concluido = await ConcluirAsync(fixture, parecer, cadastro, anterior, parecer.Leitura.Pessoa.Conta);

        doAnterior.StatusCode.Should().Be(HttpStatusCode.NotFound, await doAnterior.Content.ReadAsStringAsync());
        doAtual.StatusCode.Should().Be(HttpStatusCode.OK, await doAtual.Content.ReadAsStringAsync());
        concluido.StatusCode.Should().Be(HttpStatusCode.Created, await concluido.Content.ReadAsStringAsync());
        (await ArquivosConcluidosAsync(parecer)).Should().Be(ArquivosAnalisados.De([RecursoComReenvioDeTeste.HashDoSubstituto]));
    }

    [Fact]
    public async Task Reexame_DeOutraBancaDaAnalise_NaoListaNemAbreSemRegistrarAInscricao()
    {
        await using ParecerPelaRotaDeTeste parecer = await ParecerPelaRotaDeTeste.CriarAsync(fixture, naBancaCadastrada: true);
        CadastroParaParecer cadastro = await ComParecerAsync(parecer);
        RecursoComReenvio recurso = await RecursoComReenvioDeTeste.GravarAsync(fixture, parecer, cadastro);
        LeituraPelaRotaDeTeste outra = await LeituraDaOutraBancaAsync(parecer);
        int registrosDaInscricao = await ConferirNaBancaDoReexameAsync(parecer, recurso, cadastro.InscricaoId);

        JsonElement lista = await outra.CorpoAsync(Lista, "reexame-de-recurso-da-banca");
        using HttpResponseMessage aberto = await outra.ObterAsync(Aberto(recurso));

        lista.GetArrayLength().Should().Be(0);
        await ConferirRecusaSemDadoAsync(aberto, cadastro.InscricaoId);
        RegistrosDaInscricao(parecer, cadastro.InscricaoId).Should().Be(registrosDaInscricao);
    }

    // A recusa à outra banca só prova algo se o reexame aparece para a banca dele e se a consulta dela é registrada.
    private async Task<int> ConferirNaBancaDoReexameAsync(
        ParecerPelaRotaDeTeste parecer, RecursoComReenvio recurso, Guid inscricaoId)
    {
        JsonElement lista = await parecer.Leitura.CorpoAsync(Lista, "reexame-de-recurso-da-banca");
        lista.EnumerateArray().Should().ContainSingle()
            .Which.GetProperty("recursoId").GetGuid().Should().Be(recurso.RecursoId);
        int registros = RegistrosDaInscricao(parecer, inscricaoId);
        registros.Should().BePositive();
        return registros;
    }

    private async Task<LeituraPelaRotaDeTeste> LeituraDaOutraBancaAsync(ParecerPelaRotaDeTeste parecer)
    {
        CenarioDeCadastrosDaBanca cadastrados = parecer.Leitura.Cenario;
        VinculosDaBanca doEdital = VinculosDaBanca.From(
            cadastrados.Banca.FaseId, cadastrados.PrimeiraDaAnalise, cadastrados.Banca.EtapaId).Value!;
        AssuncaoPelaRotaDeTeste pessoa = new(fixture, new CenarioDeCadastrosDaBanca(cadastrados.Designacoes, doEdital));
        await pessoa.ConcederAsync(PermissaoSelecao.AvaliacoesAvaliar.Codigo);
        await pessoa.DesignarAsync();
        return new(fixture, pessoa);
    }

    private static async Task ConferirRecusaSemDadoAsync(HttpResponseMessage resposta, Guid inscricaoId)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, corpo);
        using JsonDocument json = JsonDocument.Parse(corpo);
        json.RootElement.GetProperty("code").GetString().Should().Be("uniplus.selecao.recurso.reexame_nao_encontrado");
        corpo.Should().NotContain("respostasQueDispensaram").And.NotContain(inscricaoId.ToString());
    }

    private int RegistrosDaInscricao(ParecerPelaRotaDeTeste parecer, Guid inscricaoId) =>
        Registros(parecer).Count(registro => registro.InscricaoId == inscricaoId);

    private static (string Caminho, Func<RegistroDecisaoAcesso, bool> FalhaEm) Falha(
        string rota, CadastroParaParecer cadastro, RecursoComReenvio recurso) => rota switch
        {
            "arquivo" => (Arquivo(recurso), registro => registro.ResourceId == recurso.ArquivoId),
            "consulta" => (Aberto(recurso), registro => registro.InscricaoId == cadastro.InscricaoId),
            _ => (Lista, registro => registro.InscricaoId == cadastro.InscricaoId),
        };

    // O que o pedido registrou, depois de conferir que ele entregou o que se pediu.
    private async Task<IReadOnlyList<RegistroDecisaoAcesso>> RegistradosPorAsync(ParecerPelaRotaDeTeste parecer, string caminho)
    {
        int antes = Registros(parecer).Count;
        using HttpResponseMessage resposta = await parecer.Leitura.ObterAsync(caminho);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return [.. Registros(parecer).Skip(antes)];
    }

    private IReadOnlyList<RegistroDecisaoAcesso> Registros(ParecerPelaRotaDeTeste parecer) =>
        [.. fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(registro => registro.ProcessoId == parecer.Leitura.Cenario.ProcessoId)];

    private WebApplicationFactory<HostAssemblyMarker> HostQueFalhaNoRegistro(Func<RegistroDecisaoAcesso, bool> falhaEm) =>
        fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureServices(servicos =>
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IRegistroOperacionalRestrito>(new RegistroQueFalhaEm(falhaEm)))));

    private async Task<ArquivosAnalisados> ArquivosConcluidosAsync(ParecerPelaRotaDeTeste parecer)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        Guid banca = parecer.Leitura.Cenario.Banca.BancaId;
        ReexameDeDocumento conclusao = await escopo.ServiceProvider.GetRequiredService<MonolitoDbContext>()
            .ReexamesDeDocumento.AsNoTracking().SingleAsync(gravada => gravada.BancaId == banca);
        ConteudoDoItemDoParecer conteudo = await escopo.ServiceProvider.GetRequiredService<ICifradorDoParecer>()
            .DecifrarItemAsync(conclusao.Id, conclusao.Conteudo, CancellationToken.None);

        return conteudo.Arquivos;
    }

    private sealed class RegistroQueFalhaEm(Func<RegistroDecisaoAcesso, bool> falhaEm) : IRegistroOperacionalRestrito
    {
        public Task RegistrarAsync(IReadOnlyList<RegistroDecisaoAcesso> registros, CancellationToken cancellationToken) =>
            registros.Any(falhaEm)
                ? throw new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("tópico fora"))
                : Task.CompletedTask;
    }
}
