namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Assertions;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A aplicação do modelo de formulário a um formulário do processo, citado pelo código, pelo HTTP, contra o
/// Postgres (UNI-REQ-0144): a cópia grava o formulário com a origem e é por valor — editar o modelo depois não
/// muda o processo —, o dado que passa de um formulário para outro respeita os índices únicos da coleta, e o
/// formulário que o processo não tem é recusado.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class AplicarModeloFormularioEndpointTests
{
    private const string FormularioComplementar = "DADOS_COMPLEMENTARES";

    private static readonly DeclaracaoDoFormulario DeOutraFase = new(ServeAFaseDeInscricao: false, Obrigatorio: true);

    private readonly CascadingFixture _fixture;

    public AplicarModeloFormularioEndpointTests(CascadingFixture fixture) => _fixture = fixture;

    [Fact(DisplayName = "A cópia grava o formulário com a origem, e editar o modelo depois não muda o processo")]
    public async Task AplicarModelo_ModeloEditadoDepois_ProcessoNaoMuda()
    {
        Guid processoId = await SemearProcessoAsync(nameof(AplicarModelo_ModeloEditadoDepois_ProcessoNaoMuda));
        Guid modeloId = await SemearModeloAsync(DeclaracaoDoFormulario.DaInscricao, "QUILOMBOLA");

        HttpResponseMessage resposta = await AplicarAsync(processoId, modeloId, FormulariosDoProcessoDeTeste.Inscricao);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        await EditarModeloAsync(modeloId, Conteudo("QUILOMBOLA", "PCD"));

        ProcessoSeletivo processo = await LerProcessoAsync(processoId);
        processo.DadosColetados.ForaDoConjuntoBasico().Select(static f => f.DadoCodigo).Should().Equal("QUILOMBOLA");
        processo.FormularioDoCodigo(FormulariosDoProcessoDeTeste.Inscricao)!.ModeloDeOrigem!.Id.Should().Be(modeloId);
        ExigirItensLigadosAoFormularioDaInscricao(processo);
    }

    [Fact]
    public async Task AplicarModelo_ModeloAntigoNoBanco_UsaConjuntoDoCodigo()
    {
        Guid processoId = await SemearProcessoAsync(nameof(AplicarModelo_ModeloAntigoNoBanco_UsaConjuntoDoCodigo));
        ConteudoDoModelo antigo = ConteudoAntigo();
        Guid modeloId = await SemearModeloAsync(DeclaracaoDoFormulario.DaInscricao, antigo);
        HttpResponseMessage resposta = await AplicarAsync(processoId, modeloId, FormulariosDoProcessoDeTeste.Inscricao);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        ProcessoSeletivo processo = await LerProcessoAsync(processoId);
        processo.DadosColetados.Select(static i => i.DadoCodigo).Should().Contain(ConjuntoBasicoDaInscricao.Dados).And.NotContain("DOCUMENTO_IDENTIFICACAO_NUMERO");
    }

    [Fact(DisplayName = "O dado de um formulário passa para o formulário da inscrição na mesma gravação, sem colidir nos índices únicos")]
    public async Task AplicarModelo_DadoDeOutroFormulario_MudaDeFormularioNaMesmaGravacao()
    {
        Guid processoId = await SemearProcessoAsync(nameof(AplicarModelo_DadoDeOutroFormulario_MudaDeFormularioNaMesmaGravacao), comFormularioComplementar: true);
        (await AplicarAsync(processoId, await SemearModeloAsync(DeOutraFase, "QUILOMBOLA"), FormularioComplementar)).StatusCode.Should().Be(HttpStatusCode.OK);

        HttpResponseMessage resposta = await AplicarAsync(processoId, await SemearModeloAsync(DeclaracaoDoFormulario.DaInscricao, "QUILOMBOLA"), FormulariosDoProcessoDeTeste.Inscricao);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        ProcessoSeletivo processo = await LerProcessoAsync(processoId);
        Guid formularioDaInscricao = processo.FormularioDoCodigo(FormulariosDoProcessoDeTeste.Inscricao)!.Id;
        processo.DadosColetados.ForaDoConjuntoBasico().Should().ContainSingle().Which.FormularioId.Should().Be(formularioDaInscricao);
        processo.FormularioDoCodigo(FormularioComplementar).Should().NotBeNull("o outro formulário continua, só sem o dado");
        processo.CamposDoFormulario(FormularioComplementar).Should().BeEmpty();
    }

    [Fact(DisplayName = "Aplicar o modelo a um formulário que o processo não tem é recusado com 422 e nada é criado")]
    public async Task AplicarModelo_FormularioInexistente_422()
    {
        Guid processoId = await SemearProcessoAsync(nameof(AplicarModelo_FormularioInexistente_422));
        Guid modeloId = await SemearModeloAsync(DeclaracaoDoFormulario.DaInscricao, "QUILOMBOLA");

        HttpResponseMessage resposta = await AplicarAsync(processoId, modeloId, "FORMULARIO_QUE_NAO_EXISTE");

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("code").GetString().Should().Be("uniplus.selecao.formulario_processo.formulario_inexistente");
        problema.RootElement.GetProperty("errors").EnumerateArray().Should().ContainSingle()
            .Which.GetProperty("field").GetString().Should().Be("formularioCodigo");
        problema.RootElement.GetProperty("detail").GetString().Should().NotContain("FORMULARIO_QUE_NAO_EXISTE");
        problema.RootElement.GetProperty("errors").EnumerateArray()
            .Select(static e => e.GetProperty("message").GetString()).Should().OnlyContain(m => !m!.Contains("FORMULARIO_QUE_NAO_EXISTE", StringComparison.Ordinal));
        (await LerProcessoAsync(processoId)).FormularioDoCodigo("FORMULARIO_QUE_NAO_EXISTE").Should().BeNull();
    }

    [Theory(DisplayName = "Aplicar sem o modelo, omitido ou nulo, é recusado com 422 como campo obrigatório e nada é criado")]
    [InlineData("""{ "formularioCodigo": "INSCRICAO" }""")]
    [InlineData("""{ "modeloId": null, "formularioCodigo": "INSCRICAO" }""")]
    public async Task AplicarModelo_SemModelo_422_Obrigatorio(string corpoJson)
    {
        Guid processoId = await SemearProcessoAsync($"{nameof(AplicarModelo_SemModelo_422_Obrigatorio)}-{Guid.CreateVersion7():N}");

        HttpResponseMessage resposta = await AplicarCorpoAsync(processoId, corpoJson);

        await RecusaDeCampoObrigatorioNoDominio.ConferirAsync(resposta, "modeloId");
        (await LerProcessoAsync(processoId)).FormularioDoCodigo(FormulariosDoProcessoDeTeste.Inscricao)!.ModeloDeOrigem.Should().BeNull();
    }

    [Fact(DisplayName = "Aplicar sem o modelo a um formulário que o processo não tem devolve as duas recusas na mesma resposta")]
    public async Task AplicarModelo_SemModeloEFormularioInexistente_422_AsDuasRecusas()
    {
        Guid processoId = await SemearProcessoAsync(nameof(AplicarModelo_SemModeloEFormularioInexistente_422_AsDuasRecusas));

        HttpResponseMessage resposta = await AplicarCorpoAsync(processoId, """{ "formularioCodigo": "FORMULARIO_QUE_NAO_EXISTE" }""");

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(
            resposta,
            ("formularioCodigo", "uniplus.selecao.formulario_processo.formulario_inexistente"),
            ("modeloId", RecusaDeCampoObrigatorioNoDominio.Code));
    }

    [Fact(DisplayName = "Aplicar o modelo informado que não existe continua recusado como modelo inexistente")]
    public async Task AplicarModelo_ModeloInformadoInexistente_422_Inexistente()
    {
        Guid processoId = await SemearProcessoAsync(nameof(AplicarModelo_ModeloInformadoInexistente_422_Inexistente));

        HttpResponseMessage resposta = await AplicarAsync(processoId, Guid.CreateVersion7(), FormulariosDoProcessoDeTeste.Inscricao);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("errors").EnumerateArray().Should().ContainSingle()
            .Which.GetProperty("field").GetString().Should().Be("modeloId");
        problema.RootElement.GetProperty("code").GetString().Should().NotBe(RecusaDeCampoObrigatorioNoDominio.Code);
    }

    [Fact(DisplayName = "O grupo repetível do modelo é gravado no processo, e reaplicar o modelo o substitui na mesma gravação")]
    public async Task AplicarModelo_ComGrupo_GravaESubstitui()
    {
        Guid processoId = await SemearProcessoAsync(nameof(AplicarModelo_ComGrupo_GravaESubstitui));
        Guid modeloId = await SemearModeloAsync(DeclaracaoDoFormulario.DaInscricao, ConteudoComGrupoDaComposicaoFamiliar());

        (await AplicarAsync(processoId, modeloId, FormulariosDoProcessoDeTeste.Inscricao)).StatusCode.Should().Be(HttpStatusCode.OK);
        HttpResponseMessage reaplicado = await AplicarAsync(processoId, modeloId, FormulariosDoProcessoDeTeste.Inscricao);

        reaplicado.StatusCode.Should().Be(HttpStatusCode.OK, await reaplicado.Content.ReadAsStringAsync());
        ProcessoSeletivo processo = await LerProcessoAsync(processoId);
        processo.GruposColetados.Should().ContainSingle().Which.Subitens.Should().ContainSingle().Which.DadoCodigo.Should().Be("DECLARA_IRPF_MEMBRO_FAMILIA");
        ExigirItensLigadosAoFormularioDaInscricao(processo);
        processo.DadosColetados.ForaDoConjuntoBasico().Select(static f => f.DadoCodigo).Should().Equal("QUILOMBOLA");
    }

    private static ConteudoDoModelo ConteudoAntigo() => Conteudo("QUILOMBOLA") with
    {
        Paginas = [new(ConjuntoBasicoDaInscricao.CodigoDaSecao, 0, TipoPaginaFormulario.Secao, null, "Dados antigos", null, null, null),
                new("DADOS", 1, TipoPaginaFormulario.Secao, null, "Dados", null, null, null),
                new("REVISAO", 2, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite, "Revisão", null, null, null)],
        Itens = [new("NOME", 0, ConjuntoBasicoDaInscricao.CodigoDaSecao, new ApresentacaoDoCampo("Nome antigo", TipoDeCampo.Texto), "LIVRE",
                new RegrasDoCampo(null, Obrigatoriedade.Sempre, [])),
                new("DOCUMENTO_IDENTIFICACAO_NUMERO", 1, ConjuntoBasicoDaInscricao.CodigoDaSecao, new ApresentacaoDoCampo("Documento", TipoDeCampo.Texto), "LIVRE",
                new RegrasDoCampo(null, Obrigatoriedade.Sempre, []))],
    };

    private static void ExigirItensLigadosAoFormularioDaInscricao(ProcessoSeletivo processo)
    {
        Guid formularioId = processo.FormularioDoCodigo(FormulariosDoProcessoDeTeste.Inscricao)!.Id;
        processo.CamposDoFormulario(FormulariosDoProcessoDeTeste.Inscricao).Should().NotBeEmpty();
        processo.Campos.Should().OnlyContain(f => f.FormularioId == formularioId);
        processo.GruposColetados.Should().OnlyContain(g => g.FormularioId == formularioId);
    }

    private async Task EditarModeloAsync(Guid modeloId, ConteudoDoModelo conteudo)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext configuracao = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ModeloFormulario modelo = await configuracao.ModelosFormulario.SingleAsync(m => m.Id == modeloId);
        modelo.Atualizar(new DescritivoDoModelo("Editado", null, null), conteudo, new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal))
            .IsSuccess.Should().BeTrue();
        await configuracao.SaveChangesAsync();
    }

    private async Task<Guid> SemearProcessoAsync(string nome, bool comFormularioComplementar = false)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, _) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(db, new OpcoesDoProcessoSeletivoPublicavel
        {
            Nome = $"{nome} {Guid.CreateVersion7()}",
            Complementar = comFormularioComplementar
                ? static p => p.DefinirFormularioSemConjuntoBasico(FormularioComplementar, p.CronogramaFases.Single().Id, obrigatorio: false)
                : null,
        });
        return processo.Id;
    }

    private Task<Guid> SemearModeloAsync(DeclaracaoDoFormulario declaracao, params string[] dados) => SemearModeloAsync(declaracao, Conteudo(dados));

    private async Task<Guid> SemearModeloAsync(DeclaracaoDoFormulario declaracao, ConteudoDoModelo conteudo)
    {
        Result<ModeloFormulario> resultado = ModeloFormulario.Criar(
            $"MODELO_{Guid.NewGuid():N}"[..30].ToUpperInvariant(), new DescritivoDoModelo("Modelo", null, null), declaracao, conteudo,
            new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal));
        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(static e => $"{e.Field}: {e.Error.Message}")));
        ModeloFormulario modelo = resultado.Value!;
        modelo.Ativar().IsSuccess.Should().BeTrue();
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        db.ModelosFormulario.Add(modelo);
        await db.SaveChangesAsync();
        await db.AprovarCatalogoAsync();
        return modelo.Id;
    }

    private static ConteudoDoModelo Conteudo(params string[] dados) => new(
        "Formulário",
        [
            new("DADOS", 0, TipoPaginaFormulario.Secao, null, "Dados", null, null, null),
            new("REVISAO", 1, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite, "Revisão e aceite", null, null, null),
        ],
        [.. dados.Select(static (dado, ordem) => new ItemDoModelo(
            dado, ordem, "DADOS", new ApresentacaoDoCampo(dado, TipoDeCampo.SimOuNao), null, new RegrasDoCampo(null, Obrigatoriedade.Sempre, [])))],
        [],
        [], []);

    private static ConteudoDoModelo ConteudoComGrupoDaComposicaoFamiliar() =>
        Conteudo("QUILOMBOLA") with
        {
            Grupos =
            [
                new GrupoDoModelo(
                    "COMPOSICAO_FAMILIAR", 1, "DADOS", "Composição familiar", new OcorrenciasDoGrupo(1, 10, IncluiCandidato: false),
                    new ExibicaoEObrigatoriedade(null, Obrigatoriedade.Sempre),
                    [new ItemDoModelo(
                        "DECLARA_IRPF_MEMBRO_FAMILIA", 0, null, new ApresentacaoDoCampo("Declara imposto de renda", TipoDeCampo.SimOuNao), null, new RegrasDoCampo(null, Obrigatoriedade.Sempre, []))]),
            ],
        };

    private async Task<ProcessoSeletivo> LerProcessoAsync(Guid processoId)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await db.ProcessosSeletivos.AsNoTracking()
            .Include(static p => p.Formularios)
            .Include(static p => p.Campos)
            .Include(static p => p.GruposColetados).ThenInclude(static g => g.Subitens)
            .SingleAsync(p => p.Id == processoId);
    }

    private Task<HttpResponseMessage> AplicarAsync(Guid processoId, Guid modeloId, string formularioCodigo) =>
        AplicarCorpoAsync(processoId, JsonSerializer.Serialize(new { modeloId, formularioCodigo }));

    private async Task<HttpResponseMessage> AplicarCorpoAsync(Guid processoId, string corpoJson)
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage request = new(
            HttpMethod.Post, new Uri($"/api/selecao/admin/processos-seletivos/{processoId}/formularios/aplicacoes-de-modelo", UriKind.Relative))
        {
            Content = new StringContent(corpoJson, System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        request.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        return await client.SendAsync(request);
    }
}
