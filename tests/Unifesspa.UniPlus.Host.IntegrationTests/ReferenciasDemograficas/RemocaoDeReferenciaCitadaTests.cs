namespace Unifesspa.UniPlus.Host.IntegrationTests.ReferenciasDemograficas;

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
public sealed class RemocaoDeReferenciaCitadaTests(MonolitoPostgresFixture fixture)
{
    private const string Conta = "conta_ficticia_exclui_referencia_demografica";

    [Fact]
    public async Task Remover_ProcessoNaoPublicadoCitaReferencia_RetornaConflitoEPreservaCadastro()
    {
        ReferenciaReservaDemografica referencia = await SemearReferenciaAsync();
        string identificador = await SemearProcessoAsync(referencia.Id);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, referencia.Id, Conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        JsonElement problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("code").GetString().Should().Be("uniplus.configuracao.referencia_reserva_demografica.remocao_bloqueada_por_processo_seletivo");
        problema.GetProperty("detail").GetString().Should().NotContain(identificador).And.Contain("1 processo seletivo não publicado");
        using HttpResponseMessage consulta = await ConsultarAsync(cliente, referencia.Id);
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Remover_SemPermissao_RetornaProibidoEPreservaCadastro()
    {
        ReferenciaReservaDemografica referencia = await SemearReferenciaAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, referencia.Id, "conta_ficticia_sem_permissao_demografia");
        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using HttpResponseMessage consulta = await ConsultarAsync(cliente, referencia.Id);
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Remover_SemCitacao_ExcluiCadastro()
    {
        ReferenciaReservaDemografica referencia = await SemearReferenciaAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, referencia.Id, Conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using HttpResponseMessage consulta = await ConsultarAsync(cliente, referencia.Id);
        consulta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static Task<HttpResponseMessage> ConsultarAsync(HttpClient cliente, Guid id) =>
        cliente.GetAsync(new Uri($"/api/configuracao/referencias-reserva-demografica/{id}", UriKind.Relative));

    private static async Task<HttpResponseMessage> RemoverAsync(HttpClient cliente, Guid id, string conta)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Delete, new Uri($"/api/configuracao/admin/referencias-reserva-demografica/{id}", UriKind.Relative));
        pedido.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return await cliente.SendAsync(pedido);
    }

    private async Task<ReferenciaReservaDemografica> SemearReferenciaAsync()
    {
        await ConcessaoParaManterReferencias.ConcederAsync(fixture.Factory.Services, Conta);
        ReferenciaReservaDemografica referencia = ReferenciaReservaDemografica.Criar($"Censo {Guid.NewGuid():N}"[..16], 79m, 1.5m, 8.5m, "Lei 12.711/2012").Value!;
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.Add(referencia);
        await banco.SaveChangesAsync();
        return referencia;
    }

    private async Task<string> SemearProcessoAsync(Guid referencia)
    {
        string identificador = $"ps-{Guid.NewGuid():N}";
        ProcessoSeletivo processo = ProcessoSeletivo.Criar("Processo de teste", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadorLegivel.Criar(identificador).Value!);
        processo.DefinirDistribuicaoVagas([Distribuicao(referencia)], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.Add(processo);
        await banco.SaveChangesAsync();
        return identificador;
    }

    private static ConfiguracaoDistribuicaoVagas Distribuicao(Guid referencia) => ConfiguracaoDistribuicaoVagas.Criar(Guid.NewGuid(),
        new DistribuicaoDeVagasDeclarada
        {
            VagasOfertadasBase = 60,
            PercentualDaReservaLegal = 0.75m,
            RegraDeDistribuicao = ReferenciaRegra.De(RegraDeDistribuicaoDeVagas.Lei12711.Codigo(), "v1", new string('7', 64)),
            RegraDeAjuste = ReferenciaRegra.De(RegraDeAjusteDaDistribuicaoDeVagas.AjusteDoTotalPeloArtigo11.Codigo(), "v1", new string('0', 64)),
            ReferenciaDemografica = ReferenciaReservaDemograficaSnapshot.Criar(referencia, "2022", 79m, 1.5m, 8.5m, "Censo 2022").Value!,
            Modalidades = [Modalidade("AC", false), .. new[] { "LB_PPI", "LB_Q", "LB_PCD", "LB_EP", "LI_PPI", "LI_Q", "LI_PCD", "LI_EP" }.Select(c => Modalidade(c, true))],
        }, new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;

    private static ModalidadeSelecionada Modalidade(string codigo, bool reservada) => ModalidadeSelecionada.Criar(
        ModalidadesNoCadastroDeTeste.Da(codigo, reservada ? NaturezaLegalModalidade.CotaReservada : NaturezaLegalModalidade.Ampla,
            reservada ? ComposicaoVagasModalidade.DentroDaReservaLegal : ComposicaoVagasModalidade.RestanteDasVagasOfertadas)).Value!;
}
