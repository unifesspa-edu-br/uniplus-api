namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Paginacao;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

/// <summary>A lista das pessoas de um curso num cálculo registrado e o detalhe de cada uma, pelas rotas, com o Postgres e a autorização reais.</summary>
[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class PessoasDoCalculoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string Consulta = "betina.pessoas.consulta";
    private static readonly string[] Sensiveis = ["situacao", "modalidades", "vaga", "colocacoesNaListaDeEspera", "desempate"];
    private static readonly string[] SemProtecao = ["inscricaoId", "numeroInscricao", "opcao", "eliminada", "posicao", "notaFinal",
        "notaSemAcrescimo", "acrescimoAplicado", "empateSemCriterio", "causasDaEliminacao"];

    private readonly WebApplicationFactory<HostAssemblyMarker> _host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);

    public async Task InitializeAsync()
    {
        foreach (string conta in new[] { Marlene, Consulta }) await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, conta);
    }

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Theory(DisplayName = "Cada conta recebe só os campos que pode ver, e nenhuma recebe o CPF")]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Listar_CadaPermissao_SoOsCamposDela(bool identificadores, bool sensiveis)
    {
        (Cenario cenario, Guid calculo) = await PrepararAsync(identificadores, sensiveis);

        JsonElement pessoas = await CorpoAsync(await ConsultarAsync(_host, Rota(cenario, calculo), Consulta), HttpStatusCode.OK);

        string[] esperados = [.. SemProtecao, .. identificadores ? ["nome"] : Array.Empty<string>(), .. sensiveis ? Sensiveis : []];
        pessoas.EnumerateArray().Should().HaveCount(2)
            .And.AllSatisfy(pessoa => pessoa.EnumerateObject().Select(static campo => campo.Name).Should().BeEquivalentTo(esperados));
        DeveOmitirOCpf(pessoas.GetRawText());
        JsonElement detalhe = await CorpoAsync(await ConsultarAsync(_host, $"{RotaDosCalculos(cenario)}/{calculo}", Consulta), HttpStatusCode.OK);
        (detalhe.GetProperty("podeVerNome").GetBoolean(), detalhe.GetProperty("podeVerModalidade").GetBoolean()).Should().Be((identificadores, sensiveis));
    }

    [Fact(DisplayName = "O nome social aparece para quem o preferiu, e o nome civil não vem junto")]
    public async Task Listar_NomeSocial()
    {
        (Cenario cenario, Guid calculo) = await PrepararAsync(identificadores: true, sensiveis: false);
        await PreferirNomeSocialAsync(cenario.Inscricoes[0], PersonasDeTeste.NomeSocialFernandaDrumond);

        JsonElement pessoas = await CorpoAsync(await ConsultarAsync(_host, Rota(cenario, calculo), Consulta), HttpStatusCode.OK);

        pessoas.EnumerateArray().Select(static pessoa => pessoa.GetProperty("nome").GetString())
            .Should().BeEquivalentTo(PersonasDeTeste.NomeSocialFernandaDrumond, Pessoas[1].Nome);
    }

    [Fact(DisplayName = "O cálculo antigo do mesmo item continua como foi registrado, e cada consulta traz só o do endereço")]
    public async Task Listar_CalculoAntigo()
    {
        (Cenario cenario, Guid antigo) = await PrepararAsync(identificadores: false, sensiveis: true);
        JsonElement antes = await CorpoAsync(await ConsultarAsync(_host, Rota(cenario, antigo), Consulta), HttpStatusCode.OK);
        Guid novo = await RegistrarComUmaEliminadaAsync(cenario);

        JsonElement depois = await CorpoAsync(await ConsultarAsync(_host, Rota(cenario, antigo), Consulta), HttpStatusCode.OK);
        JsonElement doNovo = await CorpoAsync(await ConsultarAsync(_host, Rota(cenario, novo), Consulta), HttpStatusCode.OK);

        depois.GetRawText().Should().Be(antes.GetRawText());
        antes.EnumerateArray().Select(Situacao).Should().Equal("CLASSIFICADA", "CLASSIFICADA");
        doNovo.EnumerateArray().Select(Situacao).Should().Equal("CLASSIFICADA", "ELIMINADA");
        doNovo[1].GetProperty("inscricaoId").GetGuid().Should().Be(cenario.Inscricoes[0]);
        doNovo[1].GetProperty("causasDaEliminacao")[0].GetProperty("causas")[0].GetProperty("codigo").GetString().Should().Be("SEM_RESULTADO");
        doNovo[1].GetProperty("vaga").ValueKind.Should().Be(JsonValueKind.Null, "quem pode ver recebe o campo mesmo sem vaga");
    }

    [Fact(DisplayName = "O curso fora do cálculo e o cálculo que não é do item respondem 404, cada um com o seu código")]
    public async Task Listar_ForaDoCalculo()
    {
        (Cenario cenario, Guid calculo) = await PrepararAsync(identificadores: false, sensiveis: false);

        JsonElement curso = await CorpoAsync(await ConsultarAsync(_host, Rota(cenario, calculo, Guid.CreateVersion7()), Consulta), HttpStatusCode.NotFound);
        JsonElement outro = await CorpoAsync(await ConsultarAsync(_host, Rota(cenario, Guid.CreateVersion7()), Consulta), HttpStatusCode.NotFound);

        curso.GetProperty("code").GetString().Should().Be("uniplus.selecao.classificacao.curso_fora_do_calculo");
        outro.GetProperty("code").GetString().Should().Be("uniplus.selecao.classificacao.calculo_nao_encontrado");
    }

    [Fact(DisplayName = "O filtro que revela dado sensível responde 403 a quem não o pode ver, e a situação que não existe, 422")]
    public async Task Listar_FiltrosRecusados()
    {
        (Cenario cenario, Guid calculo) = await PrepararAsync(identificadores: true, sensiveis: false);
        string rota = Rota(cenario, calculo);

        foreach (string filtro in new[] { "situacao=CLASSIFICADA", "modalidade=AC", "remanejadas=true", "situacao=ELIMINADA&modalidade=AC" })
        {
            JsonElement recusa = await CorpoAsync(await ConsultarAsync(_host, $"{rota}?{filtro}", Consulta), HttpStatusCode.Forbidden);
            recusa.GetProperty("code").GetString().Should().Be("uniplus.auth.forbidden", filtro);
        }

        (await CorpoAsync(await ConsultarAsync(_host, $"{rota}?situacao=ELIMINADA", Consulta), HttpStatusCode.OK)).GetArrayLength().Should().Be(0);
        (await CorpoAsync(await ConsultarAsync(_host, $"{rota}?situacao=OUTRA", Consulta), HttpStatusCode.UnprocessableEntity))
            .GetRawText().Should().Contain("uniplus.selecao.classificacao.situacao_no_curso_invalida");
    }

    [Fact(DisplayName = "As páginas mantêm o filtro, e a continuação de uma não serve a outro filtro")]
    public async Task Listar_DuasPaginas()
    {
        (Cenario cenario, Guid calculo) = await PrepararAsync(identificadores: false, sensiveis: true);

        using HttpResponseMessage primeira = await ConsultarAsync(_host, Rota(cenario, calculo) + "?modalidade=AC&limit=1&include_total=true", Consulta);
        string proxima = LinkDePaginacao.Proximo(primeira)!;
        using HttpResponseMessage segunda = await ConsultarAsync(_host, proxima, Consulta);
        using HttpResponseMessage trocada = await ConsultarAsync(_host, proxima.Replace("modalidade=AC", "modalidade=LI_EP", StringComparison.Ordinal), Consulta);

        LinkDePaginacao.Proximo(segunda).Should().BeNull();
        primeira.Headers.GetValues("X-Total-Count").Should().Equal("2");
        primeira.Headers.CacheControl!.NoStore.Should().BeTrue();
        (await IdsAsync(primeira)).Concat(await IdsAsync(segunda)).Should().BeEquivalentTo(cenario.Inscricoes.Values);
        trocada.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact(DisplayName = "O acesso fica registrado uma vez para cada pessoa mostrada, e não para as que ficaram em outra página")]
    public async Task Listar_RegistraCadaPessoaMostrada()
    {
        (Cenario cenario, Guid calculo) = await PrepararAsync(identificadores: true, sensiveis: true);

        Guid mostrada = (await IdsAsync(await ConsultarAsync(_host, Rota(cenario, calculo) + "?limit=1", Consulta))).Single();

        RegistroDecisaoAcesso registro = AcessosRegistrados(cenario).Should().ContainSingle().Which;
        (registro.InscricaoId, registro.Permissao).Should().Be((mostrada, PermissaoSelecao.DadosSensiveisConsultar.Codigo));
    }

    [Fact(DisplayName = "Se o acesso não pode ser registrado, a resposta é 503 e não traz pessoa nenhuma")]
    public async Task Listar_RegistroNaoGravado()
    {
        (Cenario cenario, Guid calculo) = await PrepararAsync(identificadores: true, sensiveis: true);
        await using WebApplicationFactory<HostAssemblyMarker> semRegistro = SemRegistro();

        using HttpResponseMessage resposta = await ConsultarAsync(semRegistro, Rota(cenario, calculo), Consulta);

        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await resposta.Content.ReadAsStringAsync()).Should().NotContainAny(cenario.Inscricoes.Values.Select(static id => id.ToString()))
            .And.NotContainAny(Pessoas.Select(static pessoa => pessoa.Nome));
    }

    [Theory(DisplayName = "O detalhe traz a linha da lista que a mesma conta vê, mais as edições, e nunca o CPF")]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Obter_CadaPermissao_ALinhaDaListaMaisAsEdicoes(bool identificadores, bool sensiveis)
    {
        (Cenario cenario, Guid calculo) = await PrepararAsync(identificadores, sensiveis);
        JsonElement naLista = (await CorpoAsync(await ConsultarAsync(_host, Rota(cenario, calculo), Consulta), HttpStatusCode.OK))[0];

        using HttpResponseMessage resposta = await ConsultarAsync(_host, $"{Rota(cenario, calculo)}/{naLista.GetProperty("inscricaoId").GetGuid()}", Consulta);
        JsonElement detalhe = await CorpoAsync(resposta, HttpStatusCode.OK);

        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        resposta.Content.Headers.ContentType!.MediaType.Should().Be("application/vnd.uniplus.detalhe-da-pessoa-do-calculo-da-classificacao.v1+json");
        detalhe.EnumerateObject().Select(static campo => campo.Name).Should()
            .BeEquivalentTo([.. naLista.EnumerateObject().Select(static campo => campo.Name), "edicoes"]);
        DeveTrazerSoAEdicaoUsada(detalhe);
        DeveOmitirOCpf(detalhe.GetRawText());
    }

    private static void DeveTrazerSoAEdicaoUsada(JsonElement detalhe)
    {
        JsonElement edicao = detalhe.GetProperty("edicoes").EnumerateArray().Should().ContainSingle().Which;
        (edicao.GetProperty("situacao").GetProperty("codigo").GetString(), edicao.GetProperty("usada").GetBoolean()).Should().Be(("VALIDA", true));
        edicao.GetProperty("valor").GetDecimal().Should().Be(detalhe.GetProperty("notaFinal").GetDecimal());
        edicao.GetProperty("notasDasAreas").GetArrayLength().Should().Be(5);
    }

    [Fact(DisplayName = "A edição sem resultado vem com os valores nulos, sem notas e com a causa")]
    public async Task Obter_EdicaoSemResultado()
    {
        (Cenario cenario, _) = await PrepararAsync(identificadores: false, sensiveis: false);
        Guid calculo = await RegistrarComUmaEliminadaAsync(cenario);

        JsonElement detalhe = await CorpoAsync(await ConsultarAsync(_host, $"{Rota(cenario, calculo)}/{cenario.Inscricoes[0]}", Consulta), HttpStatusCode.OK);

        JsonElement edicao = detalhe.GetProperty("edicoes").EnumerateArray().Should().ContainSingle().Which;
        edicao.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("SEM_RESULTADO");
        new[] { "valor", "valorSemAcrescimo", "motivoDaEscolha", "areaDoDesempate" }.Should().OnlyContain(campo => edicao.GetProperty(campo).ValueKind == JsonValueKind.Null);
        edicao.GetProperty("notasDasAreas").GetArrayLength().Should().Be(0);
        edicao.GetProperty("causas")[0].GetProperty("codigo").GetString().Should().Be("SEM_RESULTADO");
    }

    [Fact(DisplayName = "A inscrição que está em outro curso recebe a mesma resposta da que não existe, sem registro de acesso")]
    public async Task Obter_InscricaoForaDoCurso()
    {
        (Cenario cenario, Guid calculo) = await PrepararAsync(identificadores: true, sensiveis: true);
        string outroCurso = Rota(cenario, calculo, cenario.Processo.OfertaHumanisticaId);

        JsonElement deOutroCurso = await CorpoAsync(await ConsultarAsync(_host, $"{outroCurso}/{cenario.Inscricoes[0]}", Consulta), HttpStatusCode.NotFound);
        JsonElement inexistente = await CorpoAsync(await ConsultarAsync(_host, $"{outroCurso}/{Guid.CreateVersion7()}", Consulta), HttpStatusCode.NotFound);

        deOutroCurso.GetProperty("code").GetString().Should().Be("uniplus.selecao.classificacao.pessoa_nao_encontrada_no_curso");
        foreach (string campo in new[] { "type", "title", "status", "detail", "code" })
            deOutroCurso.GetProperty(campo).GetRawText().Should().Be(inexistente.GetProperty(campo).GetRawText(), campo);
        AcessosRegistrados(cenario).Should().BeEmpty();
    }

    [Theory(DisplayName = "O nome que a versão publicada do processo classificou como sensível só sai para quem pode consultar dados sensíveis")]
    [InlineData(true, false, false)]
    [InlineData(false, true, true)]
    public async Task ListarEObter_NomeSensivelNaVersaoPublicada(bool identificadores, bool sensiveis, bool sai)
    {
        (Cenario cenario, Guid calculo) = await PrepararAsync(identificadores, sensiveis);
        await NomeSensivelNaVersaoPublicadaDeTeste.ClassificarAsync(fixture, cenario.Processo.ProcessoId);

        JsonElement lista = await CorpoAsync(await ConsultarAsync(_host, Rota(cenario, calculo), Consulta), HttpStatusCode.OK);
        JsonElement pessoa = await CorpoAsync(await ConsultarAsync(_host, $"{Rota(cenario, calculo)}/{cenario.Inscricoes[0]}", Consulta), HttpStatusCode.OK);
        JsonElement detalhe = await CorpoAsync(await ConsultarAsync(_host, $"{RotaDosCalculos(cenario)}/{calculo}", Consulta), HttpStatusCode.OK);

        lista.EnumerateArray().Append(pessoa).Should().HaveCount(3).And.AllSatisfy(item => item.TryGetProperty("nome", out _).Should().Be(sai));
        pessoa.GetRawText().Contains(Pessoas[0].Nome, StringComparison.Ordinal).Should().Be(sai);
        detalhe.GetProperty("podeVerNome").GetBoolean().Should().Be(sai);
    }

    [Fact(DisplayName = "O detalhe registra um acesso por classe permitida, à pessoa pedida; se não pode registrar, responde 503 sem os dados dela")]
    public async Task Obter_RegistroDoAcesso()
    {
        (Cenario cenario, Guid calculo) = await PrepararAsync(identificadores: true, sensiveis: true);
        string rota = $"{Rota(cenario, calculo)}/{cenario.Inscricoes[1]}";
        await using WebApplicationFactory<HostAssemblyMarker> semRegistro = SemRegistro();

        using HttpResponseMessage recusada = await ConsultarAsync(semRegistro, rota, Consulta);
        await CorpoAsync(await ConsultarAsync(_host, rota, Consulta), HttpStatusCode.OK);

        recusada.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await recusada.Content.ReadAsStringAsync()).Should().NotContain(Pessoas[1].Nome).And.NotContain("edicoes");
        AcessosRegistrados(cenario).Select(static registro => (registro.InscricaoId, registro.Permissao)).Should().BeEquivalentTo(
            new[] { PermissaoSelecao.ClassificacaoConsultar, PermissaoSelecao.DadosIdentificadoresConsultar, PermissaoSelecao.DadosSensiveisConsultar }
                .Select(permissao => ((Guid?)cenario.Inscricoes[1], permissao.Codigo)));
    }

    private WebApplicationFactory<HostAssemblyMarker> SemRegistro() => _host.WithWebHostBuilder(static builder => builder.ConfigureTestServices(
        static servicos => servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IRegistroOperacionalRestrito, RegistroQueFalha>())));

    private RegistroDecisaoAcesso[] AcessosRegistrados(Cenario cenario) =>
    [
        .. fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Concat(_host.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados).Distinct()
            .Where(r => r.AtorContaId == Consulta && r.ProcessoId == cenario.Processo.ProcessoId && r.InscricaoId is not null),
    ];

    private async Task<(Cenario Cenario, Guid Calculo)> PrepararAsync(bool identificadores, bool sensiveis)
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        JsonElement calculo = await CorpoAsync(await PedirAsync(_host, cenario), HttpStatusCode.Created);
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services,
            [PermissaoSelecao.ClassificacaoConsultar.Codigo, .. identificadores ? [PermissaoSelecao.DadosIdentificadoresConsultar.Codigo] : Array.Empty<string>(),
                .. sensiveis ? [PermissaoSelecao.DadosSensiveisConsultar.Codigo] : Array.Empty<string>()]);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, Consulta, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Cga.OrigemId));
        return (cenario, calculo.GetProperty("id").GetGuid());
    }

    // Um segundo cálculo do mesmo item, em que a primeira pessoa não tem resultado do INEP.
    private Task<Guid> RegistrarComUmaEliminadaAsync(Cenario cenario) => _apoio.NoBancoAsync(async db =>
    {
        CalculoDaClassificacao anterior = await db.CalculosDaClassificacao.AsNoTracking().SingleAsync(c => c.ProcessoSeletivoId == cenario.Processo.ProcessoId);
        CalculoDaClassificacao novo = CalculoDaClassificacao.Registrar(
            OcorrenciaDoItemDoEdital.Criar(anterior.ProcessoSeletivoId, anterior.ItemDoEdital, anterior.CicloDoItem), anterior.NumeroDoCalculo + 1,
            new(anterior.VersaoConfiguracaoId, cenario.Processo.EtapaDoEnemId, new string('b', 64)),
            ComUmaEliminada(cenario.Processo.OfertaTecnologicaId, cenario.Inscricoes[1], cenario.Inscricoes[0]),
            new(Marlene, "Servidora de Teste", anterior.CalculadoEm));
        db.CalculosDaClassificacao.Add(novo);
        await db.SaveChangesAsync();
        return novo.Id;
    });

    private static ClassificacaoConcluida ComUmaEliminada(Guid curso, Guid classificada, Guid eliminada) => new(
        [new(curso,
            [
                new(classificada, 1, ["AC"], ResultadosDaClassificacaoDeTeste.SoUmaValida(ResultadosDaClassificacaoDeTeste.Valida(2025, 700m)),
                    ResultadosDaClassificacaoDeTeste.SemOFator(700m), new(1, classificada, null, null), false),
                new(eliminada, 1, ["AC"], new([new(ResultadosDaClassificacaoDeTeste.SemResultado(2025), null, [])], null), null, null, false),
            ],
            [new("AC", 40, 1, 39, 0, 0, null)], [new(1, classificada, "AC", "AC")], null)],
        [new(curso, [new("AC", [])])]);

    private Task<int> PreferirNomeSocialAsync(Guid inscricao, string nomeSocial) => _apoio.NoBancoAsync(async db =>
    {
        Guid preenchimento = await db.PreenchimentosDoFormulario.Where(p => p.InscricaoId == inscricao).Select(static p => p.Id).SingleAsync();
        db.RespostasDaInscricao.AddRange(
            Resposta(inscricao, preenchimento, ConjuntoBasicoDaInscricao.DesejaNomeSocial, TipoDoValorDeResposta.SimOuNao, static r => r.ValorSimOuNao = true),
            Resposta(inscricao, preenchimento, ConjuntoBasicoDaInscricao.NomeSocial, TipoDoValorDeResposta.Texto, r => r.ValorTexto = nomeSocial));
        return await db.SaveChangesAsync();
    });

    private static RespostaDaInscricaoRecord Resposta(
        Guid inscricao, Guid preenchimento, string dado, TipoDoValorDeResposta tipo, Action<RespostaDaInscricaoRecord> preencher)
    {
        RespostaDaInscricaoRecord resposta = new()
        {
            Id = Guid.CreateVersion7(),
            InscricaoId = inscricao,
            PreenchimentoId = preenchimento,
            DadoCodigo = dado,
            Origem = OrigemDaResposta.Informada,
            Tipo = tipo,
        };
        preencher(resposta);
        return resposta;
    }

    private static string Rota(Cenario cenario, Guid calculo, Guid? curso = null) =>
        $"{RotaDosCalculos(cenario)}/{calculo}/cursos/{curso ?? cenario.Processo.OfertaTecnologicaId}/pessoas";

    private static string? Situacao(JsonElement pessoa) => pessoa.GetProperty("situacao").GetProperty("codigo").GetString();

    private static async Task<Guid[]> IdsAsync(HttpResponseMessage resposta) =>
        [.. (await CorpoAsync(resposta, HttpStatusCode.OK)).EnumerateArray().Select(static pessoa => pessoa.GetProperty("inscricaoId").GetGuid())];

    private static void DeveOmitirOCpf(string corpo) =>
        corpo.Should().NotContainEquivalentOf("cpf").And.NotContainAny(Pessoas.Select(static pessoa => pessoa.Cpf));

    private sealed class RegistroQueFalha : IRegistroOperacionalRestrito
    {
        public Task RegistrarAsync(IReadOnlyList<RegistroDecisaoAcesso> registros, CancellationToken cancellationToken) =>
            throw new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("o registro não pôde ser gravado"));
    }
}
