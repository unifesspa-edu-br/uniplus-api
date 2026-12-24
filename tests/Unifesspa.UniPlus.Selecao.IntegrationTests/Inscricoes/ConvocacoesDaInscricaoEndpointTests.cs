namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static ProcessoComHabilitacaoDeTeste;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ConvocacoesDaInscricaoEndpointTests(CascadingFixture fixture)
{
    private const string Habilitacao = FormulariosDoProcessoDeTeste.Habilitacao;
    private const string ConvocacaoNaoEncontrada = "uniplus.selecao.preenchimento_da_convocacao.convocacao_nao_encontrada";
    private const string FormularioNaoEncontrado = "uniplus.selecao.preenchimento_da_convocacao.formulario_nao_encontrado";
    private const string InscricaoCancelada = "uniplus.selecao.inscricao.inscricao_cancelada";

    [Fact(DisplayName = "Quem não foi convocado recebe a lista vazia, mesmo com outra inscrição convocada no processo")]
    public async Task Listar_SemConvocacao_ListaVazia()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Listar_SemConvocacao_ListaVazia));
        await candidata.ConvocarAsync("LB_EP", Guid.CreateVersion7());

        JsonElement lista = await LerAsync(candidata.ListarAsync());

        lista.GetArrayLength().Should().Be(0);
    }

    [Fact(DisplayName = "A convocação aparece com a modalidade, o formulário obrigatório, o prazo da chamada e o rascunho aceito")]
    public async Task Listar_Convocada_TrazOFormularioComOPrazoDaChamada()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Listar_Convocada_TrazOFormularioComOPrazoDaChamada));
        Guid convocacao = (await candidata.ConvocarAsync("LB_EP", candidata.InscricaoId, Guid.CreateVersion7()))[0];

        JsonElement lida = (await LerAsync(candidata.ListarAsync())).EnumerateArray().Should().ContainSingle().Subject;

        lida.GetProperty("id").GetGuid().Should().Be(convocacao);
        lida.GetProperty("faseChave").GetString().Should().Be(FaseDaChamada);
        lida.GetProperty("modalidadeCodigo").GetString().Should().Be("LB_EP");
        lida.GetProperty("ofertaCursoId").GetGuid().Should().Be(candidata.Processo.DistribuicaoVagas.Single().OfertaCursoOrigemId);
        ConferirResumoSemNadaGuardado(lida.GetProperty("formularios").EnumerateArray().Should().ContainSingle().Subject);
    }

    [Fact(DisplayName = "Com duas chamadas, a pessoa vê o número e o prazo de cada uma, e só a adiada continua aberta depois do prazo original")]
    public async Task Listar_UmaChamadaAdiada_TrazOPrazoAtualDeCadaUma()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Listar_UmaChamadaAdiada_TrazOPrazoAtualDeCadaUma));
        Guid primeira = (await candidata.ConvocarAsync("LB_EP", candidata.InscricaoId, Guid.CreateVersion7()))[0];
        Guid segunda = await candidata.ConvocarNaSegundaChamadaAsync("AC");
        DateTimeOffset novoFim = FimDoEnvio.AddDays(5);
        await AdiarAsync(candidata.Processo.Id, numero: 2, novoFim);
        candidata.IrPara(FimDoEnvio.AddDays(1));

        JsonElement lista = await LerAsync(candidata.ListarAsync());

        lista.EnumerateArray().Select(ChamadaEPrazo).Should().Equal(
            (primeira, 1, FimDoEnvio, "ENCERRADO"), (segunda, 2, novoFim, "ABERTO"));
    }

    [Fact(DisplayName = "Cada convocação traz o curso da oferta dela na versão fixada na chamada, e a versão seguinte não muda o nome")]
    public async Task Listar_OfertasDiferentes_CadaUmaComONomeDaVersaoDela()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Listar_OfertasDiferentes_CadaUmaComONomeDaVersaoDela));
        Guid primeira = (await candidata.ConvocarAsync("LB_EP", candidata.InscricaoId))[0];
        Guid daPrimeira = candidata.Processo.DistribuicaoVagas.Single().OfertaCursoOrigemId;
        Guid daSegunda = Guid.CreateVersion7();
        ProcessoSeletivo retificado = ComDuasOfertas(
            nameof(Listar_OfertasDiferentes_CadaUmaComONomeDaVersaoDela), daPrimeira, daSegunda);

        Guid segunda = await candidata.ConvocarNaRetificacaoAsync(retificado, daSegunda);

        JsonElement lista = await LerAsync(candidata.ListarAsync());
        NomeDoCurso(lista, primeira).Should().Be(Nome(OfertaCursoDeTeste.Medicina));
        NomeDoCurso(lista, segunda).Should().Be(Nome(OfertaCursoDeTeste.Pedagogia));
    }

    [Fact(DisplayName = "Na baixa renda, o formulário abre com a modalidade entre os dados conhecidos, o grupo da família e o comprovante de renda")]
    public async Task Abrir_BaixaRenda_TrazAModalidadeEODocumentoCondicionado()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Abrir_BaixaRenda_TrazAModalidadeEODocumentoCondicionado));
        Guid convocacao = (await candidata.ConvocarAsync("LB_EP", candidata.InscricaoId))[0];

        JsonElement aberto = await LerAsync(candidata.AbrirAsync(convocacao, Habilitacao));

        aberto.GetProperty("dadosConhecidos").GetProperty("MODALIDADE_CONVOCACAO").GetString().Should().Be("LB_EP");
        Documentos(aberto).Should().BeEquivalentTo([DocumentoDeTodos, DocumentoDaBaixaRenda]);
        ConferirFormularioDaHabilitacao(aberto);
        ConferirResumoSemNadaGuardado(aberto.GetProperty("resumo"));
        aberto.GetProperty("respostas").EnumerateObject().Should().BeEmpty();
        aberto.GetProperty("aceites").GetArrayLength().Should().Be(0);
    }

    [Fact(DisplayName = "Fora da baixa renda, o comprovante de renda não é pedido")]
    public async Task Abrir_ForaDaBaixaRenda_SemODocumentoDaBaixaRenda()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Abrir_ForaDaBaixaRenda_SemODocumentoDaBaixaRenda));
        Guid convocacao = (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];

        JsonElement aberto = await LerAsync(candidata.AbrirAsync(convocacao, Habilitacao));

        aberto.GetProperty("dadosConhecidos").GetProperty("MODALIDADE_CONVOCACAO").GetString().Should().Be("AC");
        Documentos(aberto).Should().Equal(DocumentoDeTodos);
    }

    [Fact(DisplayName = "A prévia do que está na tela pede os documentos da modalidade da convocação e não grava nada")]
    public async Task Avaliar_BaixaRenda_PedeOsDocumentosSemGravar()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Avaliar_BaixaRenda_PedeOsDocumentosSemGravar));
        Guid convocacao = (await candidata.ConvocarAsync("LB_EP", candidata.InscricaoId))[0];
        (int Preenchimentos, int Respostas, int Pessoas, int Aceites) antes = await candidata.ContarGravadosAsync();

        JsonElement documentos = await LerAsync(candidata.AvaliarAsync(convocacao, Habilitacao, new { }));

        Tipos(documentos).Should().BeEquivalentTo([DocumentoDeTodos, DocumentoDaBaixaRenda]);
        (await candidata.ContarGravadosAsync()).Should().Be(antes);
    }

    [Fact(DisplayName = "A prévia recusa duas pessoas do grupo com o mesmo id")]
    public async Task Avaliar_PessoaRepetida_Retorna422()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Avaliar_PessoaRepetida_Retorna422));
        Guid convocacao = (await candidata.ConvocarAsync("LB_EP", candidata.InscricaoId))[0];
        object pessoa = new { id = "pessoa-1", respostas = new { } };
        object naTela = new { grupos = new Dictionary<string, object[]> { [GrupoDaFamilia] = [pessoa, pessoa] } };

        await ConferirRecusaAsync(candidata.AvaliarAsync(convocacao, Habilitacao, naTela),
            HttpStatusCode.UnprocessableEntity, "uniplus.selecao.inscricao.grupo_id_duplicado");
    }

    [Fact(DisplayName = "Convocação inexistente ou de outra inscrição e formulário que a chamada não pede respondem 404")]
    public async Task Abrir_ConvocacaoOuFormularioAlheio_Retorna404()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Abrir_ConvocacaoOuFormularioAlheio_Retorna404));
        IReadOnlyList<Guid> convocacoes = await candidata.ConvocarAsync("LB_EP", candidata.InscricaoId, Guid.CreateVersion7());

        await ConferirRecusaAsync(candidata.AbrirAsync(Guid.CreateVersion7(), Habilitacao), HttpStatusCode.NotFound, ConvocacaoNaoEncontrada);
        await ConferirRecusaAsync(candidata.AbrirAsync(convocacoes[1], Habilitacao), HttpStatusCode.NotFound, ConvocacaoNaoEncontrada);
        await ConferirRecusaAsync(candidata.AbrirAsync(convocacoes[0], FormulariosDoProcessoDeTeste.Inscricao), HttpStatusCode.NotFound, FormularioNaoEncontrado);
    }

    [Fact(DisplayName = "Com a inscrição cancelada, a lista e o formulário são recusados")]
    public async Task Ler_InscricaoCancelada_Retorna422()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Ler_InscricaoCancelada_Retorna422));
        Guid convocacao = (await candidata.ConvocarAsync("LB_EP", candidata.InscricaoId))[0];
        await candidata.CancelarAsync();

        await ConferirRecusaAsync(candidata.ListarAsync(), HttpStatusCode.UnprocessableEntity, InscricaoCancelada);
        await ConferirRecusaAsync(candidata.AbrirAsync(convocacao, Habilitacao), HttpStatusCode.UnprocessableEntity, InscricaoCancelada);
    }

    [Fact(DisplayName = "Listar e abrir o formulário não gravam preenchimento, resposta, pessoa de grupo nem aceite")]
    public async Task Abrir_SemGuardarNada_NaoGrava()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Abrir_SemGuardarNada_NaoGrava));
        Guid convocacao = (await candidata.ConvocarAsync("LB_EP", candidata.InscricaoId))[0];
        (int Preenchimentos, int Respostas, int Pessoas, int Aceites) antes = await candidata.ContarGravadosAsync();

        await LerAsync(candidata.ListarAsync());
        await LerAsync(candidata.AbrirAsync(convocacao, Habilitacao));

        antes.Respostas.Should().BePositive("a inscrição enviada já tem respostas, e a contagem é a dela");
        (await candidata.ContarGravadosAsync()).Should().Be(antes);
    }

    [Fact(DisplayName = "A chamada cuja publicação ainda não chegou não aparece na lista nem abre o formulário")]
    public async Task Listar_PublicacaoFutura_NaoMostra()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Listar_PublicacaoFutura_NaoMostra));
        Guid convocacao = (await candidata.ConvocarAsync("LB_EP", candidata.InscricaoId, Guid.CreateVersion7()))[0];
        await using (AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope())
        {
            await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Set<Chamada>()
                .Where(c => c.ProcessoSeletivoId == candidata.Processo.Id)
                .ExecuteUpdateAsync(atualizacao => atualizacao.SetProperty(c => c.DataPublicacao, DateTimeOffset.MaxValue.AddDays(-1)));
        }

        (await LerAsync(candidata.ListarAsync())).EnumerateArray().Should().BeEmpty();
        using HttpResponseMessage aberto = await candidata.AbrirAsync(convocacao, Habilitacao);
        aberto.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "O respondido no formulário de uma convocação anterior exige o documento na fase atual")]
    public async Task Abrir_RespondidoEmConvocacaoAnterior_ExigeODocumento()
    {
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(
            fixture, MontarComPreHabilitacao(nameof(Abrir_RespondidoEmConvocacaoAnterior_ExigeODocumento)));
        Guid anterior = await candidata.ConvocarNaPreHabilitacaoAsync("AC");
        Guid atual = (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];
        JsonElement antes = await LerAsync(candidata.AbrirAsync(atual, Habilitacao));
        Situacao(antes.GetProperty("documentos"), DocumentoDoTrabalhadorRural).Should().NotBe("PENDENTE");

        await candidata.GuardarNaPreHabilitacaoAsync(anterior);

        JsonElement aberto = await LerAsync(candidata.AbrirAsync(atual, Habilitacao));
        Situacao(aberto.GetProperty("documentos"), DocumentoDoTrabalhadorRural).Should().Be("PENDENTE");
        aberto.GetProperty("respostas").EnumerateObject().Should().BeEmpty("a resposta é do formulário anterior");
        JsonElement previa = await LerAsync(candidata.AvaliarAsync(atual, Habilitacao, new { }));
        Situacao(previa, DocumentoDoTrabalhadorRural).Should().Be("PENDENTE");
    }

    [Fact(DisplayName = "A pergunta facultativa deixada em branco num formulário anterior não deixa o documento dela pendente de resposta")]
    public async Task Abrir_FacultativaEmBrancoNoAnterior_NaoPedeODocumento()
    {
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(
            fixture, MontarComPreHabilitacao(nameof(Abrir_FacultativaEmBrancoNoAnterior_NaoPedeODocumento)));
        Guid atual = (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];

        JsonElement aberto = await LerAsync(candidata.AbrirAsync(atual, Habilitacao));
        Documentos(aberto).Should().NotContain(DocumentoDaPerguntaFacultativa);
        JsonElement previa = await LerAsync(candidata.AvaliarAsync(atual, Habilitacao, new { }));
        Tipos(previa).Should().NotContain(DocumentoDaPerguntaFacultativa);
    }

    // A versão seguinte dá outro nome ao curso da oferta da primeira convocação e acrescenta a segunda oferta.
    private static ProcessoSeletivo ComDuasOfertas(string nome, Guid daPrimeira, Guid daSegunda)
    {
        ProcessoSeletivo retificado = Montar(nome);
        ConfiguracaoDistribuicaoVagas modelo = retificado.DistribuicaoVagas.Single();
        CopiaDaOfertaDeCurso renomeada = CopiaDaOfertaDeCurso.Criar("MEDICINA_MARABA", "Medicina Veterinária", "Bacharelado",
            "Campus Universitário de Marabá", "Marabá", "REGULAR", ["MATUTINO"]).Value!;
        Result distribuida = retificado.DefinirDistribuicaoVagas(
            [Oferta(modelo, daPrimeira, renomeada), Oferta(modelo, daSegunda, OfertaCursoDeTeste.Pedagogia)],
            DadosDeModalidadeDeTeste.DoCatalogo);
        distribuida.Error.Should().BeNull();
        return retificado;
    }

    private static ConfiguracaoDistribuicaoVagas Oferta(
        ConfiguracaoDistribuicaoVagas modelo, Guid ofertaCursoId, CopiaDaOfertaDeCurso copia)
    {
        return ConfiguracaoDistribuicaoVagas.Criar(ofertaCursoId, new DistribuicaoDeVagasDeclarada
        {
            VagasOfertadasBase = modelo.VagasOfertadasBase,
            PercentualDaReservaLegal = modelo.PercentualDaReservaLegal,
            RegraDeDistribuicao = ReferenciaRegra.De(
                modelo.RegraDistribuicao.Codigo, modelo.RegraDistribuicao.Versao, modelo.RegraDistribuicao.Hash),
            Modalidades = ModalidadesDaOferta(),
        }, new DadosDaOfertaNoCadastro { OfertaCurso = copia }).Value!;
    }

    private async Task AdiarAsync(Guid processoId, int numero, DateTimeOffset novoFim)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Chamada chamada = await db.Set<Chamada>().SingleAsync(c => c.ProcessoSeletivoId == processoId && c.Numero == numero);
        Result<ProrrogacaoDaChamada> adiamento = chamada.Prorrogar(novoFim, "Instabilidade no sistema", "conta-da-equipe", null, InicioDoEnvio);
        adiamento.IsSuccess.Should().BeTrue();
        db.Set<ProrrogacaoDaChamada>().Add(adiamento.Value!);
        await db.SaveChangesAsync();
    }

    private static (Guid, int, DateTimeOffset, string?) ChamadaEPrazo(JsonElement convocacao)
    {
        JsonElement formulario = convocacao.GetProperty("formularios").EnumerateArray().Single();
        return (convocacao.GetProperty("id").GetGuid(), convocacao.GetProperty("numeroDaChamada").GetInt32(),
            formulario.GetProperty("fimDoEnvio").GetDateTimeOffset(),
            formulario.GetProperty("situacaoDoPrazo").GetProperty("codigo").GetString());
    }

    private static string Nome(CopiaDaOfertaDeCurso copia) => OfertaDeCursoCertameDto.DaCopia(Guid.Empty, copia).Nome;

    private static string? NomeDoCurso(JsonElement lista, Guid convocacao) => lista.EnumerateArray()
        .Single(c => c.GetProperty("id").GetGuid() == convocacao).GetProperty("nomeDoCurso").GetString();

    private Task<CandidataInscritaDeTeste> InscreverAsync(string nomeDoProcesso) => CandidataInscritaDeTeste.CriarAsync(fixture, nomeDoProcesso);

    private static async Task<JsonElement> LerAsync(Task<HttpResponseMessage> pedido)
    {
        using HttpResponseMessage resposta = await pedido;
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo.ToString());
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        return corpo;
    }

    private static async Task ConferirRecusaAsync(Task<HttpResponseMessage> pedido, HttpStatusCode status, string codigo)
    {
        using HttpResponseMessage resposta = await pedido;
        JsonElement problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        resposta.StatusCode.Should().Be(status, problema.ToString());
        problema.GetProperty("code").GetString().Should().Be(codigo);
    }

    private static void ConferirResumoSemNadaGuardado(JsonElement resumo)
    {
        resumo.GetProperty("codigo").GetString().Should().Be(Habilitacao);
        resumo.GetProperty("inicioDoEnvio").GetDateTimeOffset().Should().Be(InicioDoEnvio);
        resumo.GetProperty("fimDoEnvio").GetDateTimeOffset().Should().Be(FimDoEnvio);
        resumo.GetProperty("aceitaRascunho").GetBoolean().Should().BeTrue();
        resumo.GetProperty("situacao").ValueKind.Should().Be(JsonValueKind.Null);
    }

    private static void ConferirFormularioDaHabilitacao(JsonElement aberto)
    {
        JsonElement doProcesso = aberto.GetProperty("formulario");
        doProcesso.GetProperty("codigo").GetString().Should().Be(Habilitacao);
        JsonElement apresentado = doProcesso.GetProperty("formulario");
        apresentado.GetProperty("coleta").GetProperty("grupos").EnumerateArray()
            .Should().ContainSingle().Which.GetProperty("codigo").GetString().Should().Be(GrupoDaFamilia);
        apresentado.GetProperty("pressupostos").GetProperty("dados").EnumerateArray()
            .Select(static dado => dado.GetProperty("dadoCodigo").GetString()).Should().Contain("MODALIDADE_CONVOCACAO");
    }

    private static IEnumerable<string?> Documentos(JsonElement aberto) => Tipos(aberto.GetProperty("documentos"));

    private static IEnumerable<string?> Tipos(JsonElement documentos) =>
        Exigidos(documentos).Select(static documento => documento.GetProperty("tipoDocumentoCodigo").GetString());

    /// <summary>A situação do documento na lista; nula quando ele não aparece.</summary>
    private static string? Situacao(JsonElement documentos, string tipo) => Exigidos(documentos)
        .Where(documento => documento.GetProperty("tipoDocumentoCodigo").GetString() == tipo)
        .Select(static documento => documento.GetProperty("situacao").GetProperty("codigo").GetString())
        .SingleOrDefault();

    private static IEnumerable<JsonElement> Exigidos(JsonElement documentos) =>
        documentos.GetProperty("fases").EnumerateArray()
            .SelectMany(static fase => fase.GetProperty("documentos").EnumerateArray());
}
