namespace Unifesspa.UniPlus.Host.IntegrationTests.Modalidades;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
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
public sealed class RemocaoDeModalidadeCitadaTests(MonolitoPostgresFixture fixture)
{
    private const string Conta = "conta_ficticia_exclui_modalidade";

    [Fact]
    public async Task Remover_CitadaPorProcesso_RetornaConflitoEPreservaModalidade()
    {
        Modalidade modalidade = await SemearModalidadeAsync();
        await SemearProcessoAsync(modalidade);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, modalidade.Id, Conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        JsonElement problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("code").GetString().Should().Be("uniplus.configuracao.modalidade.remocao_bloqueada_por_processo_seletivo");
        problema.GetProperty("detail").GetString().Should().Contain("1 processo seletivo não publicado");
        using HttpResponseMessage consulta = await cliente.GetAsync(new Uri($"/api/configuracao/modalidades/{modalidade.Id}", UriKind.Relative));
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Remover_SemPermissao_RetornaProibidoEPreservaModalidade()
    {
        Modalidade modalidade = await SemearModalidadeAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, modalidade.Id, "conta_ficticia_sem_permissao");
        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using HttpResponseMessage consulta = await cliente.GetAsync(new Uri($"/api/configuracao/modalidades/{modalidade.Id}", UriKind.Relative));
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static async Task<HttpResponseMessage> RemoverAsync(HttpClient cliente, Guid id, string conta)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Delete, new Uri($"/api/configuracao/admin/modalidades/{id}", UriKind.Relative));
        pedido.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return await cliente.SendAsync(pedido);
    }

    private async Task<Modalidade> SemearModalidadeAsync()
    {
        await ConcessaoParaManterModalidades.ConcederAsync(fixture.Factory.Services, Conta);
        string codigo = $"MOD_{Guid.NewGuid():N}"[..14].ToUpperInvariant();
        Modalidade modalidade = Modalidade.Criar(codigo, new DeclaracaoDaModalidade(
            "Modalidade de teste", null, "AMPLA", "RESTANTE_DAS_VAGAS_OFERTADAS", null, null, null, null, null,
            PredicadoDnf.SemClausula, null, null)).Value!;
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.Add(modalidade);
        await banco.SaveChangesAsync();
        return modalidade;
    }

    private async Task SemearProcessoAsync(Modalidade modalidade)
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar("Processo de teste", TiposDeProcessoDeTeste.Sisu,
            OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadorLegivel.Criar($"ps-{Guid.NewGuid():N}").Value!);
        processo.DefinirDistribuicaoVagas([Distribuicao(modalidade)], new DadosDeModalidade(["MODALIDADE", "MODALIDADE_CONVOCACAO"],
            new Dictionary<string, string>(StringComparer.Ordinal))).IsSuccess.Should().BeTrue();
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.Add(processo);
        await banco.SaveChangesAsync();
    }

    private static ConfiguracaoDistribuicaoVagas Distribuicao(Modalidade modalidade) => ConfiguracaoDistribuicaoVagas.Criar(Guid.NewGuid(),
        new DistribuicaoDeVagasDeclarada
        {
            VagasOfertadasBase = 40,
            PercentualDaReservaLegal = 1m,
            RegraDeDistribuicao = ReferenciaRegra.De(RegraDeDistribuicaoDeVagas.Institucional.Codigo(), "v1", new string('a', 64)),
            Modalidades = [Selecionada(modalidade)],
        }, new DadosDaOfertaNoCadastro()).Value!;

    private static ModalidadeSelecionada Selecionada(Modalidade modalidade) => ModalidadeSelecionada.Criar(new ModalidadeNoCadastro
    {
        Id = modalidade.Id,
        Codigo = modalidade.Codigo.Valor,
        Nome = modalidade.Nome,
        NaturezaLegal = NaturezaLegalModalidade.Ampla,
        ComposicaoVagas = ComposicaoVagasModalidade.RestanteDasVagasOfertadas,
        RegraDeAplicabilidade = PredicadoDnf.SemClausula,
        BaseLegal = "Resolução de teste",
    }, 40).Value!;
}
