namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O endereço do convite da banca por videoconferência: o dado criado pelo cadastro entra no formulário e na versão
/// publicada, e quem responde a ele só salva e envia um endereço do Gmail. Endereços e pessoas fictícios.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class EnderecoDoGmailNaConvocacaoEndpointTests(CascadingFixture fixture)
{
    private const string Dado = EnderecoDoGmail.CodigoDoDado;
    private const string Habilitacao = FormulariosDoProcessoDeTeste.Habilitacao;
    private const string ForaDoGmail = "candidata.teste@example.com";
    private const string NoGmail = "candidata.teste@gmail.com";
    private const string Orientacao =
        "Informe um endereço do Gmail, terminado em @gmail.com. Se você não tem, crie uma conta Gmail.";

    private static readonly object DadoDoCadastro = new
    {
        codigo = Dado,
        nome = "E-mail Google para a banca por videoconferência",
        descricao = "Endereço do Gmail usado para enviar o convite da sala restrita.",
        dominio = "TEXTO",
        formato = "EMAIL",
        cardinalidade = "VALOR_UNICO",
        pontoResolucao = "HABILITACAO",
        escopo = "CANDIDATO",
        classificacaoProtecao = nameof(ClassificacaoDeProtecao.Pessoal).ToUpperInvariant(),
        finalidadeTratamento = "Enviar o convite da sala restrita da banca por videoconferência.",
        hipoteseLegal = "CUMPRIMENTO_OBRIGACAO_LEGAL",
    };

    [Fact(DisplayName = "O dado criado pelo cadastro espera a aprovação da proteção e sai na versão publicada com o formato de e-mail")]
    public async Task Publicar_DadoCriadoPeloCadastro_CongelaOFormatoDeEmail()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        await CadastrarODadoAsync(cliente);
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        (Guid processoId, Guid documentoId) = await SemearProcessoComHabilitacaoAsync();

        await ConferirEsperaDaProtecaoAsync(cliente, processoId);
        await PublicarComOItemAsync(cliente, processoId, documentoId);

        VersaoConfiguracao versao = (await EstadoDaRetificacaoNoBanco.VersoesAsync(fixture.Factory.Services, processoId)).Single();
        ItensDoDado(JsonNode.Parse(versao.ConfiguracaoCongelada)).Should().Contain(static item => item.Contains("\"EMAIL\""));
    }

    [Fact(DisplayName = "Endereço de outro domínio é recusado ao salvar e ao enviar, sem gravar nada; o do Gmail é salvo e enviado")]
    public async Task SalvarEEnviar_SoOEnderecoDoGmail()
    {
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(
            fixture, ProcessoComOEndereco(nameof(SalvarEEnviar_SoOEnderecoDoGmail)));
        Guid convocacao = (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];

        await ConferirRecusaAoSalvarEAoEnviarAsync(candidata, convocacao);
        await ConferirQueNadaFoiGravadoAsync(candidata, convocacao);

        await LerAsync(candidata.SalvarAsync(convocacao, Habilitacao, Resposta(NoGmail), await ETagAsync(candidata, convocacao)));
        await LerAsync(candidata.EnviarFormularioAsync(convocacao, Habilitacao, new { }, await ETagAsync(candidata, convocacao)));
    }

    private async Task ConferirEsperaDaProtecaoAsync(HttpClient cliente, Guid processoId)
    {
        using HttpResponseMessage pendente = await GravarOItemAsync(cliente, processoId);
        (await pendente.Content.ReadAsStringAsync()).Should().Contain("uniplus.vinculo_catalogo.dado_com_protecao_pendente");
        await AprovarAProtecaoAsync();
    }

    private static async Task PublicarComOItemAsync(HttpClient cliente, Guid processoId, Guid documentoId)
    {
        using HttpResponseMessage gravado = await GravarOItemAsync(cliente, processoId);
        gravado.IsSuccessStatusCode.Should().BeTrue(await gravado.Content.ReadAsStringAsync());
        using HttpResponseMessage publicado = await PublicacaoPeloEndpointDeTeste.PublicarAsync(cliente, processoId, documentoId);
        publicado.IsSuccessStatusCode.Should().BeTrue(await publicado.Content.ReadAsStringAsync());
    }

    private static async Task ConferirRecusaAoSalvarEAoEnviarAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        string etag = await ETagAsync(candidata, convocacao);
        using HttpResponseMessage salvo = await candidata.SalvarAsync(convocacao, Habilitacao, Resposta(ForaDoGmail), etag);
        await ConferirRecusaAsync(salvo);
        using HttpResponseMessage enviado = await candidata.EnviarFormularioAsync(convocacao, Habilitacao, Resposta(ForaDoGmail), etag);
        await ConferirRecusaAsync(enviado);
    }

    private static async Task ConferirQueNadaFoiGravadoAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        (await AbertoAsync(candidata, convocacao)).GetProperty("respostas").EnumerateObject().Should().BeEmpty();
        using HttpResponseMessage comprovante = await candidata.ComprovanteAsync(convocacao, Habilitacao, 1);
        comprovante.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static object Resposta(string endereco) => new { respostas = new Dictionary<string, string> { [Dado] = endereco } };

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().NotContain(ForaDoGmail);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        JsonElement erro = problema.RootElement.GetProperty("errors").EnumerateArray().Should().ContainSingle().Which;
        erro.GetProperty("code").GetString().Should().Be("uniplus.selecao.inscricao.endereco_fora_do_gmail");
        erro.GetProperty("field").GetString().Should().Contain(Dado);
        erro.GetProperty("message").GetString().Should().Be(Orientacao);
    }

    private static ProcessoSeletivo ProcessoComOEndereco(string nome)
    {
        ProcessoSeletivo processo = ProcessoComHabilitacaoDeTeste.Novo(nome);
        Guid fase = ProcessoComHabilitacaoDeTeste.AcrescentarHabilitacao(processo, ordem: 2);
        processo.DefinirFormularioSemConjuntoBasico(Habilitacao, fase, obrigatorio: true);
        Result definidos = processo.DefinirDadosColetados(
            FormulariosDoProcessoDeTeste.Codigo(Habilitacao), [ItemDoEndereco()], ProcessoComHabilitacaoDeTeste.CatalogoComAModalidadeDaConvocacao);
        definidos.IsSuccess.Should().BeTrue(string.Join(" | ", definidos.Errors.Select(static e => $"{e.Field}: {e.Error.Message}")));
        return processo;
    }

    private static DadoColetado ItemDoEndereco() => DadoColetadoDeTeste.Coletando(Dado, 0)
        .ComRotulo("E-mail do Gmail")
        .DeTexto("EMAIL")
        .ComObrigatoriedade(Obrigatoriedade.Sempre)
        .NaSecao(FormularioDeTeste.Secao)
        .Construir();

    private async Task CadastrarODadoAsync(HttpClient cliente)
    {
        string conta = $"cadastro-do-endereco-{Guid.NewGuid():N}";
        await ConcessoesDeTeste.ConcederPermissoesAsync(fixture.Factory.Services, conta, PermissaoConfiguracao.DadosCandidatoManter.Codigo);
        using HttpRequestMessage post = ProcessoSeletivoHttp.Requisicao(HttpMethod.Post, "/api/configuracao/admin/dados-candidato");
        post.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        post.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        post.Content = JsonContent.Create(DadoDoCadastro);
        using HttpResponseMessage criado = await cliente.SendAsync(post);
        criado.StatusCode.Should().Be(HttpStatusCode.Created, await criado.Content.ReadAsStringAsync());
    }

    private async Task<(Guid ProcessoId, Guid DocumentoId)> SemearProcessoComHabilitacaoAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(
            escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>(),
            OpcoesComHabilitacao());
        return (processo.Id, documento.Id);
    }

    private static OpcoesDoProcessoSeletivoPublicavel OpcoesComHabilitacao() => new()
    {
        Nome = $"Endereço do convite {Guid.CreateVersion7()}",
        FasesAdicionais = [HabilitacaoEmChamadas()],
        Complementar = static p => FormularioDeTeste.GarantirFormulario(p, PapelDoFormularioDeTeste.Habilitacao),
    };

    private static FaseCronograma HabilitacaoEmChamadas() => FaseDoCronogramaPublicavelDeTeste.Criar(
        FaseDoCronogramaPublicavelDeTeste.OrigemNoEdital("HABILITACAO") with { OrganizadaEmChamadas = true },
        2,
        new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero),
        new DateTimeOffset(2026, 2, 10, 12, 0, 0, TimeSpan.Zero));

    private static async Task<HttpResponseMessage> GravarOItemAsync(HttpClient cliente, Guid processoId)
    {
        using HttpRequestMessage put = ProcessoSeletivoHttp.Requisicao(
            HttpMethod.Put, $"/api/selecao/admin/processos-seletivos/{processoId}/formularios/{Habilitacao}/itens");
        put.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        put.Content = JsonContent.Create(new
        {
            itens = new[] { FormularioDeInscricaoHttp.Item(Dado, 0, "E-mail do Gmail", "TEXTO", paginaCodigo: FormularioDeTeste.Secao) },
        });
        return await cliente.SendAsync(put);
    }

    private async Task AprovarAProtecaoAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        int alterados = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE configuracao.dados_do_candidato SET protecao_situacao = 'APROVADA' WHERE codigo = {Dado}");
        alterados.Should().Be(1);
    }

    // Os objetos do documento congelado que citam o dado, cada um como texto.
    private static IEnumerable<string> ItensDoDado(JsonNode? no) => no switch
    {
        JsonObject objeto => (objeto.Any(static p => p.Value is JsonValue valor && valor.ToString() == Dado) ? [objeto.ToJsonString()] : Enumerable.Empty<string>())
            .Concat(objeto.SelectMany(static p => ItensDoDado(p.Value))),
        JsonArray lista => lista.SelectMany(ItensDoDado),
        _ => [],
    };

    private static async Task<JsonElement> AbertoAsync(CandidataInscritaDeTeste candidata, Guid convocacao) =>
        await LerAsync(candidata.AbrirAsync(convocacao, Habilitacao));

    private static async Task<string> ETagAsync(CandidataInscritaDeTeste candidata, Guid convocacao) =>
        (await AbertoAsync(candidata, convocacao)).GetProperty("eTag").GetString()!;

    private static async Task<JsonElement> LerAsync(Task<HttpResponseMessage> pedido)
    {
        using HttpResponseMessage resposta = await pedido;
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        return JsonSerializer.Deserialize<JsonElement>(corpo);
    }
}
