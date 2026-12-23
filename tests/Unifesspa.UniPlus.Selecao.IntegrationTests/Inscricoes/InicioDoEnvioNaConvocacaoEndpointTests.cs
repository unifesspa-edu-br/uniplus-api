namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static ProcessoComHabilitacaoDeTeste;

/// <summary>Iniciar pela borda o envio dos documentos do formulário de uma convocação. Pessoas fictícias.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class InicioDoEnvioNaConvocacaoEndpointTests(CascadingFixture fixture)
{
    private const string Habilitacao = FormulariosDoProcessoDeTeste.Habilitacao;
    private const string CpfDoMembro = "CPF_DO_MEMBRO";
    private const string Documentos = "uniplus.selecao.documento_da_inscricao.";
    private const string ForaDoPrazo = "uniplus.selecao.formulario_processo.envio_fora_do_prazo";
    private const string Obrigatorio = "uniplus.validacao.obrigatorio";
    private const string TipoNuncaAceito = "application/vnd.ms-excel";

    private static readonly TimeSpan PrazoDaConcorrencia = TimeSpan.FromSeconds(30);

    private static readonly object Candidata = Pessoa("candidata", CandidatoComoMembro.ProprioCandidato, "2000-01-01");
    private static readonly object Mae = Pessoa("mae", "PAI_OU_MAE", "1975-05-12");
    private static readonly object Filho = Pessoa("filho", "FILHO", "2020-03-03");
    private static readonly object Irmao = Pessoa("irmao", "IRMAO", "2014-08-20");

    [Fact(DisplayName = "Fora do prazo, o que falta e o que o arquivo tem de errado saem juntos, e cada correção leva à seguinte")]
    public async Task IniciarEnvio_TudoErrado_SomaAsRecusasEEncadeia()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverComFamiliaAsync(nameof(IniciarEnvio_TudoErrado_SomaAsRecusasEEncadeia));
        Guid convocacao = await ConvocarAsync(candidata);
        await GuardarFamiliaAsync(candidata, convocacao, Candidata, Mae);
        Guid cpf = await ExigenciaAsync(candidata, convocacao, CpfDoMembro, "mae");

        await ConferirSequenciaAsync(candidata, convocacao, cpf);

        (await ContarApresentacoesAsync(candidata)).Should().Be(1, "as recusas não gravam nada");
    }

    [Fact(DisplayName = "O início não devolve ETag: o rascunho com o anterior é recusado, e relido o formulário grava no mesmo preenchimento")]
    public async Task IniciarEnvio_MudaOETagDoFormulario()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(IniciarEnvio_MudaOETagDoFormulario));
        Guid convocacao = await ConvocarAsync(candidata);
        string anterior = await ETagAsync(candidata, convocacao);
        Guid rg = await ExigenciaAsync(candidata, convocacao, DocumentoDeTodos);
        int antes = (await candidata.ContarGravadosAsync()).Preenchimentos;

        using HttpResponseMessage iniciado = await candidata.IniciarEnvioAsync(convocacao, Habilitacao, Pedido(rg));

        iniciado.StatusCode.Should().Be(HttpStatusCode.Created, await iniciado.Content.ReadAsStringAsync());
        iniciado.Headers.ETag.Should().BeNull();
        await ConferirRascunhoAsync(candidata, convocacao, anterior, HttpStatusCode.PreconditionFailed);
        await ConferirRascunhoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao), HttpStatusCode.OK);
        (await candidata.ContarGravadosAsync()).Preenchimentos.Should().Be(antes + 1);
    }

    [Fact(DisplayName = "A segunda convocação usa o mesmo documento, que passa ao preenchimento dela")]
    public async Task IniciarEnvio_DuasConvocacoes_MesmoDocumento()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(IniciarEnvio_DuasConvocacoes_MesmoDocumento));
        Guid primeira = await ConvocarAsync(candidata);
        Guid rg = await ExigenciaAsync(candidata, primeira, DocumentoDeTodos);
        Guid apresentacao = await IniciarAsync(candidata, primeira, Pedido(rg));
        Guid segunda = await candidata.ConvocarNaSegundaChamadaAsync("LB_PPI");

        (await IniciarAsync(candidata, segunda, Pedido(rg))).Should().Be(apresentacao);

        (await ConvocacaoDoDocumentoAsync(candidata, apresentacao)).Should().Be(segunda);
    }

    [Fact(DisplayName = "Cada pessoa tem o próprio documento: o CPF da mãe não serve ao irmão")]
    public async Task IniciarEnvio_DocumentoPorPessoa()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverComFamiliaAsync(nameof(IniciarEnvio_DocumentoPorPessoa));
        Guid convocacao = await ConvocarAsync(candidata);
        await GuardarFamiliaAsync(candidata, convocacao, Candidata, Mae, Irmao);
        Guid cpf = await ExigenciaAsync(candidata, convocacao, CpfDoMembro, "mae");

        Guid daMae = await IniciarAsync(candidata, convocacao, Pedido(cpf, "mae"));
        Guid doIrmao = await IniciarAsync(candidata, convocacao, Pedido(cpf, "irmao"));

        doIrmao.Should().NotBe(daMae);
        await ConferirRecusaAsync(candidata, convocacao, Pedido(cpf, "irmao", daMae), HttpStatusCode.NotFound,
            ("apresentacaoId", Documentos + "apresentacao_nao_encontrada"));
    }

    [Fact(DisplayName = "Retirar a pessoa da família remove o arquivo pendente dela")]
    public async Task IniciarEnvio_PessoaRetirada_RemoveOArquivoPendente()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverComFamiliaAsync(nameof(IniciarEnvio_PessoaRetirada_RemoveOArquivoPendente));
        Guid convocacao = await ConvocarAsync(candidata);
        await GuardarFamiliaAsync(candidata, convocacao, Candidata, Mae, Filho);
        Guid certidao = await ExigenciaAsync(candidata, convocacao, "CERTIDAO_DO_MENOR", "filho");
        Guid apresentacao = await IniciarAsync(candidata, convocacao, Pedido(certidao, "filho"));

        await GuardarFamiliaAsync(candidata, convocacao, Candidata, Mae);

        (await candidata.ConsultarAsync(db => db.ArquivosDaApresentacao.CountAsync(a => a.ApresentacaoId == apresentacao))).Should().Be(0);
        (await ContarApresentacoesAsync(candidata)).Should().Be(0);
    }

    [Fact(DisplayName = "De dois inícios simultâneos, um cria o documento e o outro recebe o conflito")]
    public async Task IniciarEnvio_Simultaneos_UmCriaEOOutroRecebeConflito()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(IniciarEnvio_Simultaneos_UmCriaEOOutroRecebeConflito));
        Guid convocacao = await ConvocarAsync(candidata);
        Guid rg = await ExigenciaAsync(candidata, convocacao, DocumentoDeTodos);

        await ConferirDisputaAsync(candidata, convocacao, rg);

        (await ContarApresentacoesAsync(candidata)).Should().Be(1);
    }

    private static async Task ConferirDisputaAsync(CandidataInscritaDeTeste candidata, Guid convocacao, Guid exigencia)
    {
        PausaNoAvancoDaRevisao pausa = new();
        await using WebApplicationFactory<HostAssemblyMarker> host = candidata.HostComPausa(pausa);
        using HttpClient cliente = host.CreateClient();
        Task<HttpResponseMessage> retido = candidata.IniciarEnvioAsync(convocacao, Habilitacao, Pedido(exigencia), cliente);
        try
        {
            await pausa.Aguardando.WaitAsync(PrazoDaConcorrencia);
            using HttpResponseMessage criado = await candidata.IniciarEnvioAsync(convocacao, Habilitacao, Pedido(exigencia)).WaitAsync(PrazoDaConcorrencia);
            criado.StatusCode.Should().Be(HttpStatusCode.Created, await criado.Content.ReadAsStringAsync());
            pausa.Liberar();
            await ConferirConflitoAsync(retido);
        }
        finally { pausa.Liberar(); }
    }

    private static async Task ConferirConflitoAsync(Task<HttpResponseMessage> pedido)
    {
        using HttpResponseMessage recusado = await pedido.WaitAsync(PrazoDaConcorrencia);
        string corpo = await recusado.Content.ReadAsStringAsync();
        recusado.StatusCode.Should().Be(HttpStatusCode.Conflict, corpo);
        corpo.Should().Contain(Documentos + "inscricao_alterada");
    }

    private static async Task ConferirSequenciaAsync(CandidataInscritaDeTeste candidata, Guid convocacao, Guid cpf)
    {
        candidata.IrPara(FimDoEnvio.AddDays(1));
        (string?, string) prazo = (null, ForaDoPrazo);
        await ConferirRecusaAsync(candidata, convocacao, new { tipoDeMidia = TipoNuncaAceito }, HttpStatusCode.UnprocessableEntity,
            prazo, ("exigenciaId", Obrigatorio), ("tamanhoBytes", Obrigatorio), ("tipoDeMidia", Documentos + "formato_nao_aceito_pela_exigencia"));
        await ConferirRecusaAsync(candidata, convocacao, PedidoErrado(cpf), HttpStatusCode.UnprocessableEntity, [prazo, .. RecusasDoPedidoErrado]);
        candidata.IrPara(InicioDoEnvio.AddDays(1));
        await ConferirRecusaAsync(candidata, convocacao, PedidoErrado(cpf), HttpStatusCode.UnprocessableEntity, RecusasDoPedidoErrado);
        await IniciarAsync(candidata, convocacao, Pedido(cpf, "mae"));
    }

    private static (string?, string)[] RecusasDoPedidoErrado =>
    [
        ("ocorrenciaId", Documentos + "ocorrencia_invalida"),
        ("apresentacaoId", Documentos + "apresentacao_nao_encontrada"),
        ("tipoDeMidia", Documentos + "formato_nao_aceito_pela_exigencia"),
        ("tamanhoBytes", Documentos + "tamanho_excedido"),
    ];

    private static object PedidoErrado(Guid exigencia) => new
    {
        exigenciaId = exigencia,
        ocorrenciaId = "vizinho",
        apresentacaoId = Guid.CreateVersion7(),
        tipoDeMidia = TipoNuncaAceito,
        tamanhoBytes = 100_000_000,
    };

    private static object Pedido(Guid exigencia, string? pessoa = null, Guid? apresentacao = null) => new
    {
        exigenciaId = exigencia,
        ocorrenciaId = pessoa,
        apresentacaoId = apresentacao,
        tipoDeMidia = "application/pdf",
        tamanhoBytes = 2048,
    };

    private static async Task ConferirRecusaAsync(
        CandidataInscritaDeTeste candidata, Guid convocacao, object pedido, HttpStatusCode status, params (string?, string)[] esperadas)
    {
        using HttpResponseMessage resposta = await candidata.IniciarEnvioAsync(convocacao, Habilitacao, pedido);
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        resposta.StatusCode.Should().Be(status, corpo.ToString());
        corpo.GetProperty("errors").EnumerateArray()
            .Select(static e => (e.TryGetProperty("field", out JsonElement campo) ? campo.GetString() : null, e.GetProperty("code").GetString()!))
            .Should().Equal(esperadas);
    }

    /// <summary>Inicia o envio, confere o 201 e devolve a apresentação que o recebeu.</summary>
    private static async Task<Guid> IniciarAsync(CandidataInscritaDeTeste candidata, Guid convocacao, object pedido)
    {
        using HttpResponseMessage resposta = await candidata.IniciarEnvioAsync(convocacao, Habilitacao, pedido);
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, corpo.ToString());
        return corpo.GetProperty("apresentacaoId").GetGuid();
    }

    private static async Task ConferirRascunhoAsync(CandidataInscritaDeTeste candidata, Guid convocacao, string etag, HttpStatusCode status)
    {
        using HttpResponseMessage salvo = await candidata.SalvarAsync(convocacao, Habilitacao, new { }, etag);
        salvo.StatusCode.Should().Be(status, await salvo.Content.ReadAsStringAsync());
    }

    private static async Task GuardarFamiliaAsync(CandidataInscritaDeTeste candidata, Guid convocacao, params object[] familia)
    {
        object rascunho = new { grupos = new Dictionary<string, object[]> { [GrupoDaFamilia] = familia } };
        using HttpResponseMessage salvo = await candidata.SalvarAsync(convocacao, Habilitacao, rascunho, await ETagAsync(candidata, convocacao));
        salvo.StatusCode.Should().Be(HttpStatusCode.OK, await salvo.Content.ReadAsStringAsync());
    }

    private static async Task<JsonElement> AbrirAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        using HttpResponseMessage aberto = await candidata.AbrirAsync(convocacao, Habilitacao);
        JsonElement corpo = await aberto.Content.ReadFromJsonAsync<JsonElement>();
        aberto.StatusCode.Should().Be(HttpStatusCode.OK, corpo.ToString());
        return corpo;
    }

    private static async Task<string> ETagAsync(CandidataInscritaDeTeste candidata, Guid convocacao) =>
        (await AbrirAsync(candidata, convocacao)).GetProperty("eTag").GetString()!;

    private static async Task<Guid> ExigenciaAsync(CandidataInscritaDeTeste candidata, Guid convocacao, string documento, string? pessoa = null) =>
        (await AbrirAsync(candidata, convocacao)).GetProperty("documentos").GetProperty("fases").EnumerateArray()
            .SelectMany(static fase => fase.GetProperty("documentos").EnumerateArray())
            .First(d => d.GetProperty("tipoDocumentoCodigo").GetString() == documento && d.GetProperty("ocorrenciaId").GetString() == pessoa)
            .GetProperty("exigenciaId").GetGuid();

    private static Task<int> ContarApresentacoesAsync(CandidataInscritaDeTeste candidata) =>
        candidata.ConsultarAsync(db => db.ApresentacoesDeDocumento.CountAsync(a => a.InscricaoId == candidata.InscricaoId));

    // A convocação do preenchimento em que o documento está.
    private static Task<Guid?> ConvocacaoDoDocumentoAsync(CandidataInscritaDeTeste candidata, Guid apresentacao) =>
        candidata.ConsultarAsync(db => (
            from documento in db.ApresentacoesDeDocumento
            join preenchimento in db.PreenchimentosDoFormulario on documento.PreenchimentoId equals preenchimento.Id
            where documento.Id == apresentacao
            select preenchimento.ConvocacaoId).SingleAsync());

    private Task<CandidataInscritaDeTeste> InscreverAsync(string nomeDoProcesso) =>
        CandidataInscritaDeTeste.CriarAsync(fixture, nomeDoProcesso);

    private Task<CandidataInscritaDeTeste> InscreverComFamiliaAsync(string nomeDoProcesso) =>
        CandidataInscritaDeTeste.CriarAsync(fixture, ProcessoComFamiliaNaHabilitacaoDeTeste.Montar(nomeDoProcesso));

    private static async Task<Guid> ConvocarAsync(CandidataInscritaDeTeste candidata) =>
        (await candidata.ConvocarAsync("LB_EP", candidata.InscricaoId))[0];

    private static object Pessoa(string id, string parentesco, string nascimento) => new
    {
        id,
        respostas = new Dictionary<string, string>
        {
            [ProcessoComFamiliaNaHabilitacaoDeTeste.Parentesco] = parentesco,
            [IdadeDoMembro.Nascimento] = nascimento,
        },
    };
}
