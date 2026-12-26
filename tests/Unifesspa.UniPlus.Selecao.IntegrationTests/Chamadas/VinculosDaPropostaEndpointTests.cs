namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Chamadas;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDaPublicacaoDeChamada;
using static ConferenciaDaRecusa;

/// <summary>O vínculo ativo de graduação de quem a chamada convocaria, consultado na hora para a unidade conferir a lista.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class VinculosDaPropostaEndpointTests(CascadingFixture fixture)
{
    private const string Convocados = "ingresso:convocacoes:consultar";

    // Os testes dividem a unidade: a conta própria de cada um evita que herde a concessão que outro deixou.
    private readonly string _conta = $"conta-que-confere-o-vinculo-{Guid.CreateVersion7():N}";

    [Fact(DisplayName = "Cada convocado vem com a situação, sem CPF nem nome, com um registro de acesso por inscrição")]
    public async Task Get_ComResposta_SituacaoERegistro()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarAsync("vínculo na proposta");
        cenario.Academico.PossuiVinculo = true;

        using HttpResponseMessage resposta = await ConsultarAsync(cenario);

        (await SituacoesAsync(resposta)).Should().Equal((PrimeiroNumero, "COM_VINCULO"), (SegundoNumero, "COM_VINCULO"));
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        (await resposta.Content.ReadAsStringAsync()).Should()
            .NotContain(PersonasDeTeste.FernandaDrumond.Valor).And.NotContain(PersonasDeTeste.NomeSocialFernandaDrumond);
        cenario.Academico.Consultas.Should().Be(1);
        ConferirUmRegistroPorInscricao(cenario);
    }

    [Fact(DisplayName = "Sem resposta do sistema acadêmico, todos vêm como ainda não verificados, e a chamada é publicada sem nova consulta")]
    public async Task Get_SemResposta_PendenteEPublica()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarAsync("vínculo sem resposta");

        using HttpResponseMessage resposta = await ConsultarAsync(cenario);

        (await SituacoesAsync(resposta)).Should().Equal((PrimeiroNumero, "PENDENTE"), (SegundoNumero, "PENDENTE"));
        await cenario.PublicarConsultadaAsync();
        cenario.Academico.Consultas.Should().Be(1);
    }

    [Fact(DisplayName = "A resposta não é guardada: cada pedido consulta de novo")]
    public async Task Get_ComResposta_NaoGuarda()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarAsync("vínculo não guardado");
        cenario.Academico.PossuiVinculo = false;

        using HttpResponseMessage primeira = await ConsultarAsync(cenario);
        using HttpResponseMessage segunda = await ConsultarAsync(cenario);

        (await SituacoesAsync(segunda)).Should().OnlyContain(static lida => lida.Situacao == "SEM_VINCULO");
        cenario.Academico.Consultas.Should().Be(2);
        (await GuardadasAsync(cenario)).Should().Be(0);
    }

    [Fact(DisplayName = "Quando nenhum documento da fase depende do vínculo, ninguém é consultado")]
    public async Task Get_SemDocumento_NaoSeAplica()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarAsync("vínculo que não se aplica");
        cenario.FaseLida.DependeDoVinculo = false;

        using HttpResponseMessage resposta = await ConsultarAsync(cenario);

        (await SituacoesAsync(resposta)).Should().Equal((PrimeiroNumero, "NAO_SE_APLICA"), (SegundoNumero, "NAO_SE_APLICA"));
        cenario.Academico.Consultas.Should().Be(0);
    }

    [Fact(DisplayName = "Enquanto espera o sistema acadêmico, a consulta não segura transação no banco")]
    public async Task Get_DuranteAEspera_NaoSeguraTransacao()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarAsync("vínculo sem transação");
        await using WebApplicationFactory<HostAssemblyMarker> host = cenario.HostComTransacoesDoPedido("/proposta/convocados/vinculo-ativo");
        using HttpClient cliente = host.CreateClient();
        TransacoesDoPedido transacoes = host.Services.GetRequiredService<TransacoesDoPedido>();
        int? abertas = null;
        cenario.Academico.DuranteAEspera = async () => abertas = await transacoes.AbertasAsync();

        using HttpResponseMessage resposta = await cenario.ConsultarAsync(Caminho(cenario.OfertaCursoId), _conta, cliente: cliente);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        transacoes.Aberturas.Should().BeGreaterThan(0);
        abertas.Should().Be(0);
    }

    [Fact(DisplayName = "O registro de acesso que não se grava devolve 503, sem consultar ninguém")]
    public async Task Get_RegistroIndisponivel_503SemConsulta()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarAsync("vínculo sem registro");

        using HttpResponseMessage resposta = await cenario.ConsultarSemRegistroDasInscricoesAsync(Caminho(cenario.OfertaCursoId));

        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        cenario.Academico.Consultas.Should().Be(0);
    }

    [Fact(DisplayName = "Sem consultar convocados é o mesmo 404 da fase inexistente, sem consultar ninguém")]
    public async Task Get_SemPermissao_404SemConsulta()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarAsync("vínculo sem alcance");

        using HttpResponseMessage resposta = await cenario.ConsultarAsync(
            Caminho(cenario.OfertaCursoId), $"conta-sem-permissao-{Guid.CreateVersion7():N}");

        await ConferirRecusaAsync(resposta, HttpStatusCode.NotFound, "uniplus.selecao.processo_seletivo.nao_encontrado");
        cenario.Academico.Consultas.Should().Be(0);
    }

    // As duas inscrições do resultado, na fase com um documento que depende do vínculo.
    private async Task<CenarioDaPublicacaoDeChamada> CriarAsync(string nome)
    {
        CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, nome);
        cenario.FaseLida.DependeDoVinculo = true;
        await cenario.ConcederNaUnidadeDaFaseAsync(_conta, Convocados);
        return cenario;
    }

    private static string Caminho(Guid ofertaCursoId) => $"/proposta/convocados/vinculo-ativo?numero=1&ofertaCursoId={ofertaCursoId}";

    private Task<HttpResponseMessage> ConsultarAsync(CenarioDaPublicacaoDeChamada cenario) =>
        cenario.ConsultarAsync(Caminho(cenario.OfertaCursoId), _conta);

    private static async Task<List<(string? Numero, string? Situacao)>> SituacoesAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return [.. (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("convocados").EnumerateArray()
            .Select(static item => (item.GetProperty("numeroInscricao").GetString(),
                item.GetProperty("vinculoAtivo").GetProperty("codigo").GetString()))];
    }

    private void ConferirUmRegistroPorInscricao(CenarioDaPublicacaoDeChamada cenario)
    {
        RegistroDecisaoAcesso[] registros = [.. cenario.Servicos.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(registro => registro.AtorContaId == _conta && registro.InscricaoId is not null)];
        registros.Should().OnlyContain(static registro => registro.Permitido && registro.Permissao == Convocados);
        registros.Select(static registro => registro.InscricaoId)
            .Should().BeEquivalentTo(new Guid?[] { cenario.PrimeiraInscricaoId, cenario.SegundaInscricaoId });
    }

    private static Task<int> GuardadasAsync(CenarioDaPublicacaoDeChamada cenario) => NoBancoAsync(cenario, contexto =>
        contexto.Set<ConsultaDeVinculoRecord>().CountAsync(guardada =>
            guardada.InscricaoId == cenario.PrimeiraInscricaoId || guardada.InscricaoId == cenario.SegundaInscricaoId));

    private static async Task<int> NoBancoAsync(CenarioDaPublicacaoDeChamada cenario, Func<UniPlusDbContext, Task<int>> consulta)
    {
        await using AsyncServiceScope escopo = cenario.Servicos.CreateAsyncScope();
        return await consulta(escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>());
    }
}
