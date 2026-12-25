namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static DocumentosDaConvocacaoPelaBordaDeTeste;
using static ProcessoComHabilitacaoDeTeste;

/// <summary>
/// A idade no envio da habilitação pela borda: a do dia da leitura antes do primeiro envio da convocação e a do dia dele depois,
/// para quem se inscreveu e para a banca. A candidata faz 18 anos durante o prazo da chamada. Pessoas fictícias.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class IdadeNoEnvioDaHabilitacaoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string Dado = "IDADE_NO_ENVIO_DA_HABILITACAO";
    private const string DocumentoDeMaior = "TITULO_ELEITOR";
    private const string DocumentoDeMenor = "AUTORIZACAO_DO_RESPONSAVEL";
    private const string Pergunta = "PESCADOR_ARTESANAL";

    // Faz 18 anos em 07/02/2026: depois do envio em 05/02 e antes do fim do prazo, em 10/02.
    private const string Nascimento = "2008-02-07";

    private static readonly DateTimeOffset DepoisDoAniversario = new(2026, 2, 8, 12, 0, 0, TimeSpan.Zero);

    private static Dictionary<string, DadoDerivadoCongelado> DadosCalculados { get; } =
        new(ProcessoComFamiliaNaHabilitacaoDeTeste.DadosCalculadosComAMaioridade, StringComparer.Ordinal)
        {
            [Dado] = DadosDerivadosCongeladosDeTeste.Padrao["IDADE_NA_DATA_DO_ENVIO"] with
            {
                Codigo = Dado,
                Nome = "Idade no envio da habilitação",
            },
        };

    private static object Respostas => new { respostas = new Dictionary<string, bool> { [Pergunta] = true } };

    public Task InitializeAsync() => AprovarProtecaoDoDadoAsync();

    // O banco é o mesmo dos outros testes da coleção: o dado fica aprovado mesmo quando o teste falha.
    public Task DisposeAsync() => AprovarProtecaoDoDadoAsync();

    [Fact(DisplayName = "Quem faz 18 anos entre a abertura e o envio passa a dever o documento, sem perder o que guardou no rascunho")]
    public async Task Enviar_AniversarioEntreAAberturaEOEnvio_PedeODocumento()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Enviar_AniversarioEntreAAberturaEOEnvio_PedeODocumento));
        Guid convocacao = await ConvocarNaAmplaAsync(candidata);
        ConferirAbertura(await AbrirAsync(candidata, convocacao), idade: 17, DocumentoDeMenor);
        await ResponderNoRascunhoAsync(candidata, convocacao);
        string guardado = await ETagAsync(candidata, convocacao);

        candidata.IrPara(DepoisDoAniversario);
        await ConferirRecusaPeloDocumentoAsync(candidata, convocacao, guardado);

        JsonElement aberto = await AbrirAsync(candidata, convocacao);
        ConferirAbertura(aberto, idade: 18, DocumentoDeMaior);
        aberto.GetProperty("respostas").GetProperty(Pergunta).GetBoolean().Should().BeTrue();
        await AnexarVerificadoAsync(candidata, convocacao, DocumentoDeMaior);
        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
    }

    [Fact(DisplayName = "Quem enviou aos 17 anos corrige depois de fazer 18 sem dever documento novo, e a idade continua 17")]
    public async Task Corrigir_DepoisDoAniversario_MantemAIdadeDoPrimeiroEnvio()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Corrigir_DepoisDoAniversario_MantemAIdadeDoPrimeiroEnvio));
        Guid convocacao = await ConvocarNaAmplaAsync(candidata);

        await EnviarECorrigirDepoisDoAniversarioAsync(candidata, convocacao);

        ConferirAbertura(await AbrirAsync(candidata, convocacao), idade: 17, DocumentoDeMenor);
        (await ComprovantesAsync(candidata, convocacao)).Should().HaveCount(2);
    }

    [Fact(DisplayName = "Depois do aniversário e do novo envio, a banca vê a idade do primeiro envio e não traz o documento de quem é maior")]
    public async Task AbrirNaBanca_DepoisDoNovoEnvio_MostraAIdadeDoPrimeiroEnvio()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(AbrirNaBanca_DepoisDoNovoEnvio_MostraAIdadeDoPrimeiroEnvio));
        ConsultaDosConvocadosPelaRotaDeTeste presidencia = await ComPresidenciaDaBancaAsync(candidata.Processo);
        Guid convocacao = await ConvocarNaAmplaAsync(candidata);
        await EnviarECorrigirDepoisDoAniversarioAsync(candidata, convocacao);

        JsonElement cadastro = await AbrirCadastroAsync(presidencia, convocacao);

        IdadeMostrada(cadastro).Should().Be("17");
        cadastro.GetProperty("itens").EnumerateArray().Select(static item => item.GetProperty("exigencia").GetProperty("nome").GetString())
            .Should().Equal($"Documento {DocumentoDeMenor}");
    }

    [Fact(DisplayName = "A idade no envio da habilitação não é gravada entre as respostas, nem no primeiro envio nem no novo")]
    public async Task Enviar_ECorrigir_NaoGravaAIdade()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Enviar_ECorrigir_NaoGravaAIdade));
        Guid convocacao = await ConvocarNaAmplaAsync(candidata);

        await EnviarECorrigirDepoisDoAniversarioAsync(candidata, convocacao);

        List<string> gravados = await candidata.ConsultarAsync(db => db.RespostasDaInscricao
            .Where(r => r.InscricaoId == candidata.InscricaoId).Select(static r => r.DadoCodigo).ToListAsync());
        gravados.Should().Contain(Pergunta).And.NotContain(Dado);
    }

    private static void ConferirAbertura(JsonElement aberto, int idade, string documento)
    {
        aberto.GetProperty("dadosConhecidos").GetProperty(Dado).GetInt32().Should().Be(idade);
        Todos(aberto.GetProperty("documentos")).Select(static d => d.GetProperty("tipoDocumentoCodigo").GetString())
            .Should().Equal(documento);
    }

    private static async Task ResponderNoRascunhoAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        using HttpResponseMessage salvo = await candidata.SalvarAsync(convocacao, Habilitacao, Respostas, await ETagAsync(candidata, convocacao));
        salvo.StatusCode.Should().Be(HttpStatusCode.OK, await salvo.Content.ReadAsStringAsync());
    }

    private static async Task ConferirRecusaPeloDocumentoAsync(CandidataInscritaDeTeste candidata, Guid convocacao, string etag)
    {
        Guid exigencia = candidata.Processo.DocumentosExigidos.Single(static d => d.TipoDocumentoCodigo == DocumentoDeMaior).Id;
        await ConferirRecusasAsync(candidata.EnviarFormularioAsync(convocacao, Habilitacao, new { }, etag),
            HttpStatusCode.UnprocessableEntity, ($"documentos.{exigencia}", "uniplus.selecao.inscricao.documento_obrigatorio_ausente"));
    }

    private static async Task EnviarECorrigirDepoisDoAniversarioAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
        candidata.IrPara(DepoisDoAniversario);
        // Depois do primeiro envio não há rascunho: a correção vai no próprio envio.
        using HttpResponseMessage corrigido = await candidata.EnviarFormularioAsync(
            convocacao, Habilitacao, Respostas, await ETagAsync(candidata, convocacao));
        corrigido.StatusCode.Should().Be(HttpStatusCode.OK, await corrigido.Content.ReadAsStringAsync());
    }

    private static async Task<Guid> ConvocarNaAmplaAsync(CandidataInscritaDeTeste candidata) =>
        (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];

    // A presidência abre qualquer cadastro da banca, sem precisar assumi-lo.
    private async Task<ConsultaDosConvocadosPelaRotaDeTeste> ComPresidenciaDaBancaAsync(ProcessoSeletivo processo)
    {
        ConsultaDosConvocadosPelaRotaDeTeste presidencia = new(fixture, new(fixture, processo));
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(fixture.Factory.Services, presidencia.Conta, UnidadesDeTeste.Cga.OrigemId,
            PermissaoSelecao.AvaliacoesAvaliar.Codigo, PermissaoSelecao.AvaliacoesConduzir.Codigo, PermissaoSelecao.AvaliacoesConsultar.Codigo);
        await presidencia.Convocados.DesignarAsync(presidencia.Convocados.Bancas[0], new(TestAuthHandler.DefaultIssuer, presidencia.Conta));
        await presidencia.Convocados.DefinirModoAsync(FormaDeEncaminhamento.Automatica);
        return presidencia;
    }

    private static async Task<JsonElement> AbrirCadastroAsync(ConsultaDosConvocadosPelaRotaDeTeste presidencia, Guid convocacao)
    {
        ConvocadosParaAsBancasDeTeste bancas = presidencia.Convocados;
        Guid encaminhamento = (await bancas.AguardarEncaminhamentosAsync(convocacao)).Single().Id;
        Guid cadastro = await bancas.NoBancoAsync(db => db.AvaliacoesDaConvocacao
            .Where(a => a.EncaminhamentoId == encaminhamento).Select(static a => a.Id).SingleAsync());
        string resumo = await bancas.RotaDoResumoAsync(convocacao, bancas.Bancas[0]);
        using HttpResponseMessage resposta = await presidencia.ObterAsync(
            resumo.Replace("resumo-das-avaliacoes", $"avaliacoes/{cadastro}", StringComparison.Ordinal));
        return await ConsultaDosConvocadosPelaRotaDeTeste.CorpoAsync(resposta);
    }

    private static string? IdadeMostrada(JsonElement cadastro) => cadastro.GetProperty("dadosCalculados").EnumerateArray()
        .SelectMany(static pessoa => pessoa.GetProperty("itens").EnumerateArray())
        .Single(static item => item.GetProperty("dadoCodigo").GetString() == Dado).GetProperty("valor").GetString();

    private Task<CandidataInscritaDeTeste> InscreverAsync(string nomeDoProcesso) => CandidataInscritaDeTeste.CriarAsync(
        fixture, Montar(nomeDoProcesso),
        new Dictionary<string, JsonElement> { ["DATA_NASCIMENTO"] = JsonSerializer.SerializeToElement(Nascimento) }, DadosCalculados);

    // Além do documento de quem é maior, o facultativo de quem é menor faz a banca usar, e mostrar, a idade de quem tem 17 anos.
    private static ProcessoSeletivo Montar(string nome)
    {
        ProcessoSeletivo processo = ProcessoComBancasNaHabilitacaoDeTeste.Montar(nome, quantasBancas: 1);
        PerguntarCitandoAIdade(processo);
        Guid fase = processo.CronogramaFases.Single(static f => f.OrganizadaEmChamadas).Id;
        Guid banca = ProcessoComBancasNaHabilitacaoDeTeste.Bancas(processo)[0];
        Guid etapa = processo.Etapas.Single(e => e.Bancas.Any(b => b.Id == banca)).Id;
        DocumentoExigido deMaior = Exigencia(fase, DocumentoDeMaior, [Condicao(Dado, Operador.MaiorIgual, 18)], etapaId: etapa);
        DocumentoExigido deMenor = Exigencia(
            fase, DocumentoDeMenor, [Condicao(Dado, Operador.MenorIgual, 17)], obrigatorio: false, etapaId: etapa);
        processo.DefinirDocumentosExigidos(
            [RegraDeComprovacao.CriarRegraDeDocumento(deMaior, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(deMenor, 1).Value!])
            .IsSuccess.Should().BeTrue();
        return processo;
    }

    // Os dados conhecidos da abertura são os que o formulário cita: a pergunta facultativa cita a idade e dá o que guardar no rascunho.
    private static void PerguntarCitandoAIdade(ProcessoSeletivo processo)
    {
        DadoColetado pergunta = DadoColetadoDeTeste.Coletando(Pergunta, 1)
            .ComRotulo("Você é pescador artesanal?")
            .ExibidoQuando(ExibicaoDeTeste.Quando(Dado, Operador.MaiorIgual, 16))
            .NaSecao(FormularioDeTeste.Secao)
            .Construir();
        processo.DefinirDadosColetados(FormulariosDoProcessoDeTeste.Codigo(Habilitacao), [pergunta], CatalogoComAModalidadeDaConvocacao)
            .IsSuccess.Should().BeTrue();
    }

    private async Task AprovarProtecaoDoDadoAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        int alterados = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE configuracao.dados_do_candidato SET protecao_situacao = 'APROVADA' WHERE codigo = {Dado}");
        alterados.Should().Be(1);
    }
}
