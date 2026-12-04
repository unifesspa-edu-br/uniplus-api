namespace Unifesspa.UniPlus.Host.IntegrationTests.OfertasCurso;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(MonolitoHostCollection.Name)]
public sealed class RemocaoDeOfertaCitadaTests(MonolitoPostgresFixture fixture)
{
    private const string ContaQueExclui = "conta_ficticia_exclui_oferta";

    [Fact]
    public async Task Remover_ProcessoComSituacaoPublicadaCitaOferta_RetornaConflitoEPreservaOferta()
    {
        OfertaCurso oferta = await SemearOfertaAsync();
        (Guid processo, string identificador) = await SemearProcessoAsync(oferta.Id);
        await DefinirSituacaoPublicadaAsync(processo);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, oferta.Id);
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        JsonElement problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("code").GetString().Should().Be("uniplus.configuracao.oferta_curso.remocao_bloqueada_por_processo_seletivo");
        problema.GetProperty("detail").GetString().Should().Contain(identificador);
        using HttpResponseMessage consulta = await cliente.GetAsync(new Uri($"/api/configuracao/ofertas-curso/{oferta.Id}", UriKind.Relative));
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Remover_ProcessoEmRascunhoCitaOferta_RetornaConflito()
    {
        OfertaCurso oferta = await SemearOfertaAsync();
        await SemearProcessoAsync(oferta.Id);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, oferta.Id);
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        JsonElement problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("code").GetString().Should().Be("uniplus.configuracao.oferta_curso.remocao_bloqueada_por_processo_seletivo");
    }

    [Fact]
    public async Task Remover_ProcessoEmRascunho_OcultaIdentificadorNaRecusa()
    {
        OfertaCurso oferta = await SemearOfertaAsync();
        (_, string identificador) = await SemearProcessoAsync(oferta.Id);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, oferta.Id);
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        JsonElement problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("detail").GetString().Should().NotContain(identificador).And.Contain("1 processo seletivo não publicado");
    }

    [Fact]
    public async Task Remover_OfertaSemProcesso_RetornaSemConteudo()
    {
        OfertaCurso oferta = await SemearOfertaAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, oferta.Id);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Remover_SemPermissaoDeManterOfertas_RetornaProibidoEPreservaOferta()
    {
        OfertaCurso oferta = await SemearOfertaAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, oferta.Id, "conta_ficticia_sem_permissao");
        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using HttpResponseMessage consulta = await cliente.GetAsync(new Uri($"/api/configuracao/ofertas-curso/{oferta.Id}", UriKind.Relative));
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static async Task<HttpResponseMessage> RemoverAsync(HttpClient cliente, Guid id, string conta = ContaQueExclui)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Delete, new Uri($"/api/configuracao/admin/ofertas-curso/{id}", UriKind.Relative));
        pedido.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return await cliente.SendAsync(pedido);
    }

    private async Task<OfertaCurso> SemearOfertaAsync()
    {
        await ConcessaoParaManterOfertas.ConcederAsync(fixture.Factory.Services, ContaQueExclui);
        string sufixo = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        Curso curso = Curso.Criar($"CUR_{sufixo}", "Curso de teste", "Bacharelado", "Graduação", null).Value!;
        LocalOferta local = LocalOferta.Criar(new("CAMPUS_SEDE", null, "1504208", "Marabá", "PA", null, null), DateTimeOffset.UtcNow).Value!;
        UnidadeOfertante unidade = UnidadeOfertante.Criar(Guid.NewGuid(), "FACET", "Faculdade de teste", "Faculdade").Value!;
        OfertaCurso oferta = OfertaCurso.Criar(curso.Id, local.Id, unidade,
            new DeclaracaoDaOfertaDeCurso($"OFC_{sufixo}", "REGULAR", null, "EXTENSIVO", "REGULAR", ["MATUTINO"])).Value!;
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.AddRange(curso, local, oferta);
        await banco.SaveChangesAsync();
        return oferta;
    }

    private async Task<(Guid Id, string Identificador)> SemearProcessoAsync(Guid oferta)
    {
        string identificador = $"ps-{Guid.NewGuid():N}";
        ProcessoSeletivo processo = ProcessoSeletivo.Criar("Processo de teste", TiposDeProcessoDeTeste.Sisu,
            OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadorLegivel.Criar(identificador).Value!);
        processo.DefinirDistribuicaoVagas([Distribuicao(oferta)], new DadosDeModalidade(["MODALIDADE", "MODALIDADE_CONVOCACAO"],
            new Dictionary<string, string>(StringComparer.Ordinal))).IsSuccess.Should().BeTrue();
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.Add(processo);
        await banco.SaveChangesAsync();
        return (processo.Id, identificador);
    }

    private async Task DefinirSituacaoPublicadaAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await banco.Database.ExecuteSqlInterpolatedAsync($"UPDATE selecao.processos_seletivos SET situacao = 'PUBLICADO' WHERE id = {processo}");
    }

    private static ConfiguracaoDistribuicaoVagas Distribuicao(Guid oferta) => ConfiguracaoDistribuicaoVagas.Criar(oferta,
        new DistribuicaoDeVagasDeclarada
        {
            VagasOfertadasBase = 40,
            PercentualDaReservaLegal = 1m,
            RegraDeDistribuicao = ReferenciaRegra.De(RegraDeDistribuicaoDeVagas.Institucional.Codigo(), "v1", new string('a', 64)),
            Modalidades = [Modalidade()],
        }, new DadosDaOfertaNoCadastro()).Value!;

    private static ModalidadeSelecionada Modalidade() => ModalidadeSelecionada.Criar(new ModalidadeNoCadastro
    {
        Id = Guid.NewGuid(),
        Codigo = "AC",
        Nome = "Ampla concorrência",
        NaturezaLegal = NaturezaLegalModalidade.Ampla,
        ComposicaoVagas = ComposicaoVagasModalidade.RestanteDasVagasOfertadas,
        RegraDeAplicabilidade = PredicadoDnf.SemClausula,
        BaseLegal = "Resolução de teste",
    }, 40).Value!;
}
