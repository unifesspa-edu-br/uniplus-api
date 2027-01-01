namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.DocumentosDaConvocacaoPelaBordaDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessoComHabilitacaoDeTeste;

/// <summary>A recusa do novo envio com o cadastro em análise, pela rota. Pessoas fictícias.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class EnvioComOCadastroEmAnaliseTests(CascadingFixture fixture)
{
    private const string Complemento = "COMPLEMENTO_DA_HABILITACAO";
    private const string EmAnalise = "uniplus.selecao.preenchimento_da_convocacao.cadastro_em_analise";
    private const string TituloDaAnalise = "Cadastro em análise";
    private const string MensagemDaAnalise = "Seu cadastro está em análise. Não é possível enviar o formulário de novo neste momento.";

    [Fact(DisplayName = "Com a opção desligada e o cadastro assumido, o novo envio é recusado sem gravar nada")]
    public async Task Reenviar_ComOCadastroAssumido_RecusaSemGravarNada()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await CriarAsync(
            nameof(Reenviar_ComOCadastroAssumido_RecusaSemGravarNada), permiteEnviarEmAnalise: false);
        string etag = await EnviarOPrimeiroAsync(caso);
        await AssumirAsync(caso);
        int comprovantes = (await ComprovantesAsync(caso.Candidata, caso.ConvocacaoId)).Count;
        int apresentacoes = await ContarApresentacoesAsync(caso.Candidata);
        (int Preenchimentos, int Respostas, int Pessoas, int Aceites) gravados = await caso.Candidata.ContarGravadosAsync();

        using HttpResponseMessage recusa = await EnviarAsync(caso, etag);

        await ConferirRecusadoPelaAnaliseAsync(recusa);
        (await ComprovantesAsync(caso.Candidata, caso.ConvocacaoId)).Should().HaveCount(comprovantes);
        (await ContarApresentacoesAsync(caso.Candidata)).Should().Be(apresentacoes);
        (await caso.Candidata.ContarGravadosAsync()).Should().Be(gravados);
    }

    [Fact(DisplayName = "A lista, a abertura e o envio dizem o mesmo código do cadastro em análise")]
    public async Task ListaAberturaEEnvio_DizemOMesmoCodigo()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await CriarAsync(
            nameof(ListaAberturaEEnvio_DizemOMesmoCodigo), permiteEnviarEmAnalise: false);
        string etag = await EnviarOPrimeiroAsync(caso);
        await AssumirAsync(caso);
        using HttpResponseMessage lista = await caso.Candidata.ListarAsync();
        JsonElement daLista = await lista.Content.ReadFromJsonAsync<JsonElement>();
        lista.StatusCode.Should().Be(HttpStatusCode.OK, daLista.ToString());
        JsonElement aberto = await AbrirAsync(caso.Candidata, caso.ConvocacaoId);

        ConferirImpedimento(ResumoNaLista(daLista, caso.ConvocacaoId));
        ConferirImpedimento(aberto.GetProperty("resumo"));
        using HttpResponseMessage recusa = await EnviarAsync(caso, etag);
        await ConferirRecusadoPelaAnaliseAsync(recusa);
    }

    [Fact(DisplayName = "A recusa não identifica quem está com o cadastro")]
    public async Task Recusa_NaoIdentificaQuemAnalisa()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await CriarAsync(
            nameof(Recusa_NaoIdentificaQuemAnalisa), permiteEnviarEmAnalise: false);
        string etag = await EnviarOPrimeiroAsync(caso);
        await AssumirAsync(caso);

        using HttpResponseMessage recusa = await EnviarAsync(caso, etag);

        string corpo = await recusa.Content.ReadAsStringAsync();
        recusa.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        problema.RootElement.GetProperty("code").GetString().Should().Be(EmAnalise);
        problema.RootElement.GetProperty("title").GetString().Should().Be(TituloDaAnalise);
        problema.RootElement.GetProperty("detail").GetString().Should().Be(MensagemDaAnalise);
        corpo.Should().NotContain(caso.Avaliadora.Conta);
        corpo.Should().NotContain(caso.Designacao.Id.ToString());
    }

    [Fact(DisplayName = "O primeiro envio de outro formulário da convocação é aceito com o cadastro em análise")]
    public async Task PrimeiroEnvio_DeOutroFormularioDaConvocacao_Aceita()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await CriarAsync(
            nameof(PrimeiroEnvio_DeOutroFormularioDaConvocacao_Aceita), permiteEnviarEmAnalise: false, ajustar: AcrescentarComplemento);
        await EnviarOPrimeiroAsync(caso);
        await AssumirAsync(caso);
        string etag = await ETagAsync(caso.Candidata, caso.ConvocacaoId, Complemento);

        using HttpResponseMessage enviado = await EnviarAsync(caso, etag, Complemento);

        string corpo = await enviado.Content.ReadAsStringAsync();
        enviado.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
    }

    [Fact(DisplayName = "A opção é lida na versão da chamada, e não na vigente")]
    public async Task Reenviar_ComAOpcaoLigadaNaVigente_RecusaPelaVersaoDaChamada()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await CriarAsync(
            nameof(Reenviar_ComAOpcaoLigadaNaVigente_RecusaPelaVersaoDaChamada), permiteEnviarEmAnalise: false);
        string etag = await EnviarOPrimeiroAsync(caso);
        await AssumirAsync(caso);
        int versao = await RetificarComAOpcaoLigadaAsync(caso);
        versao.Should().BeGreaterThan(1);

        using HttpResponseMessage recusa = await EnviarAsync(caso, etag);

        await ConferirRecusadoPelaAnaliseAsync(recusa);
    }

    private Task<ConvocadaNaPreAnaliseDeTeste> CriarAsync(
        string nome, bool? permiteEnviarEmAnalise, Action<ProcessoSeletivo>? ajustar = null) =>
        ConvocadaNaPreAnaliseDeTeste.CriarAsync(fixture, nome, permiteEnviarEmAnalise: permiteEnviarEmAnalise, ajustar: ajustar);

    private static void AcrescentarComplemento(ProcessoSeletivo processo)
    {
        Guid fase = processo.CronogramaFases.Single(static fase => fase.Chave.Valor == FaseDaChamada).Id;
        processo.DefinirFormularioSemConjuntoBasico(Complemento, fase, obrigatorio: true);
        processo.DefinirDadosColetados(FormulariosDoProcessoDeTeste.Codigo(Complemento), [], CatalogoComAModalidadeDaConvocacao)
            .IsSuccess.Should().BeTrue();
        processo.Formularios.Single(static formulario => formulario.Codigo.Valor == Complemento)
            .DeclararEnvioComOCadastroEmAnalise(false);
    }

    private static async Task<string> EnviarOPrimeiroAsync(ConvocadaNaPreAnaliseDeTeste caso) =>
        (await EnviarAceitoAsync(caso.Candidata, caso.ConvocacaoId, await ETagAsync(caso.Candidata, caso.ConvocacaoId, Habilitacao))).ETag;

    private static async Task AssumirAsync(ConvocadaNaPreAnaliseDeTeste caso)
    {
        using HttpResponseMessage assumido = await caso.AssumirAsync();
        assumido.StatusCode.Should().Be(HttpStatusCode.Created, await assumido.Content.ReadAsStringAsync());
    }

    private static Task<HttpResponseMessage> EnviarAsync(ConvocadaNaPreAnaliseDeTeste caso, string etag, string formulario = Habilitacao) =>
        caso.Candidata.EnviarFormularioAsync(caso.ConvocacaoId, formulario, new { }, etag);

    private static async Task<string> ETagAsync(CandidataInscritaDeTeste candidata, Guid convocacao, string formulario)
    {
        using HttpResponseMessage aberto = await candidata.AbrirAsync(convocacao, formulario);
        JsonElement corpo = await aberto.Content.ReadFromJsonAsync<JsonElement>();
        aberto.StatusCode.Should().Be(HttpStatusCode.OK, corpo.ToString());
        return corpo.GetProperty("eTag").GetString()!;
    }

    private static JsonElement ResumoNaLista(JsonElement lista, Guid convocacaoId) =>
        lista.EnumerateArray().Single(convocacao => convocacao.GetProperty("id").GetGuid() == convocacaoId)
            .GetProperty("formularios").EnumerateArray().Single();

    private static void ConferirImpedimento(JsonElement resumo)
    {
        resumo.GetProperty("aceitaEnvio").GetBoolean().Should().BeFalse();
        JsonElement impedimento = resumo.GetProperty("impedimentosDoEnvio").EnumerateArray().Single();
        impedimento.GetProperty("codigo").GetString().Should().Be(EmAnalise);
        impedimento.GetProperty("mensagem").GetString().Should().Be(MensagemDaAnalise);
    }

    private static async Task ConferirRecusadoPelaAnaliseAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().Contain(EmAnalise);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        problema.RootElement.GetProperty("code").GetString().Should().Be(EmAnalise);
    }

    private static Task<int> RetificarComAOpcaoLigadaAsync(ConvocadaNaPreAnaliseDeTeste caso) =>
        caso.Candidata.ConsultarAsync(async db =>
        {
            ProcessoSeletivo retificado = (await ProcessoSeletivoRepositoryDeTeste.Criar(db)
                .ObterComConfiguracaoAsync(caso.Candidata.Processo.Id, CancellationToken.None))!;
            retificado.Formularios.Single(static formulario => formulario.Codigo.Valor == Habilitacao)
                .DeclararEnvioComOCadastroEmAnalise(true);
            VersaoConfiguracao versao = await PublicacaoDoProcessoDeTeste.GravarRetificacaoVigenteAPartirDeAsync(db,
                caso.Candidata.Processo.Id, retificado, PublicacaoDoProcessoDeTeste.DadosDoEdital(), InicioDoEnvio,
                ProcessoComFamiliaNaHabilitacaoDeTeste.DadosCalculadosComAMaioridade);
            return versao.NumeroVersao;
        });
}
