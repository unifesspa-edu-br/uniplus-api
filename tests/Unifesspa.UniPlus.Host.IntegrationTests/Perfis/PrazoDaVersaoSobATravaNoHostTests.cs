namespace Unifesspa.UniPlus.Host.IntegrationTests.Perfis;

using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Unifesspa.UniPlus.Autorizacao.Application.Commands.Perfis;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Host.IntegrationTests.Instalacao;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Verificador.Contratos;

/// <summary>
/// O instante de uma transição sobre o perfil é lido depois da trava: a requisição que espera a trava e atravessa o
/// prazo encontra a pendente vencida, e a rotina de expiração e a decisão sobre o mesmo perfil se resolvem por quem
/// trava primeiro.
/// </summary>
[Collection(MonolitoDaInstalacaoCollection.Name)]
public sealed class PrazoDaVersaoSobATravaNoHostTests : AprovacaoDaVersaoNoHostTestBase, IDisposable
{
    private static readonly TimeSpan MargemDoPrazo = TimeSpan.FromMinutes(1);

    private readonly RelogioAvancavelDeTeste _relogio = new();
    private readonly WebApplicationFactory<HostAssemblyMarker> _host;

    public PrazoDaVersaoSobATravaNoHostTests(MonolitoDaInstalacaoFixture fixture)
        : base(fixture)
    {
        _host = Fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
        {
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(new RelogioEmMicrossegundos(_relogio)));
        }));
    }

    [Fact(DisplayName = "A decisão que espera a trava e atravessa o prazo encontra a versão expirada e não a põe em vigor")]
    public async Task Decisao_AtravessaOPrazoNaEspera_EncontraAVersaoExpirada()
    {
        (Envio vigente, Envio versao) = await VigenteEPendenteVerificadaAsync();
        using HttpClient gestao = await GestaoAsync();
        await ExpirarEmAsync(versao, MargemDoPrazo);

        using HttpResponseMessage resposta = await ChamarAtravessandoOPrazoAsync(vigente.PerfilId, () => AprovarBrutoAsync(gestao, versao, EtapaGestao));

        await ConferirRecusaDoPerfilAsync(resposta, HttpStatusCode.UnprocessableEntity, "versao_expirada");
        (await SituacaoDaVersaoNoBancoAsync(versao.VersaoId)).Should().Be("EXPIRADA");
        (await DecisoesAsync(versao.VersaoId)).Should().BeEmpty();
        (await VigenciasAsync(vigente.PerfilId)).Should().ContainSingle(v => v.Aberta && v.VersaoId == vigente.VersaoId);
    }

    [Fact(DisplayName = "A remoção que espera a trava e atravessa o prazo expira a pendente em vez de cancelá-la por contenção")]
    public async Task Remocao_AtravessaOPrazoNaEspera_ExpiraAPendente()
    {
        (Envio vigente, Envio versao) = await VigenteEPendenteVerificadaAsync();
        using HttpClient gestor = await GestorAsync();
        await ExpirarEmAsync(versao, MargemDoPrazo);

        using HttpResponseMessage resposta = await ChamarAtravessandoOPrazoAsync(
            vigente.PerfilId, () => RemoverBrutoAsync(gestor, vigente.PerfilId, [Sensivel]));

        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        (await SituacaoDaVersaoNoBancoAsync(versao.VersaoId)).Should().Be("EXPIRADA");
    }

    [Fact(DisplayName = "A decisão que trava primeiro expira a versão vencida e a rotina que vem depois não expira nada")]
    public async Task DecisaoTravaPrimeiro_ExpiraUmaSoVez()
    {
        (Envio vigente, Envio versao) = await VigenteEPendenteVencidaAsync();
        using HttpClient gestao = await GestaoAsync();
        await using TransacaoRetidaDeTeste trava = await TravarOPerfilAsync(vigente.PerfilId);

        Task<HttpResponseMessage> decisao = AprovarBrutoAsync(gestao, versao, EtapaGestao);
        await trava.AguardarBloqueioAsync();
        AtravessarOPrazo();
        Task<int> rotina = ExpirarAsync();
        await ConfirmarQuandoDuasEsperamAsync(trava);

        using HttpResponseMessage resposta = await decisao;
        await ConferirRecusaDoPerfilAsync(resposta, HttpStatusCode.UnprocessableEntity, "versao_expirada");
        (await rotina).Should().Be(0);
        await ConferirVersaoSoExpiradaAsync(vigente, versao);
    }

    [Fact(DisplayName = "A rotina que trava primeiro expira a versão vencida e a decisão que vem depois a encontra expirada")]
    public async Task RotinaTravaPrimeiro_ADecisaoEncontraAVersaoExpirada()
    {
        (Envio vigente, Envio versao) = await VigenteEPendenteVencidaAsync();
        using HttpClient gestao = await GestaoAsync();
        AtravessarOPrazo();
        await using TransacaoRetidaDeTeste trava = await TravarOPerfilAsync(vigente.PerfilId);

        Task<int> rotina = ExpirarAsync();
        await trava.AguardarBloqueioAsync();
        Task<HttpResponseMessage> decisao = AprovarBrutoAsync(gestao, versao, EtapaGestao);
        await ConfirmarQuandoDuasEsperamAsync(trava);

        (await rotina).Should().Be(1);
        using HttpResponseMessage resposta = await decisao;
        await ConferirRecusaDoPerfilAsync(resposta, HttpStatusCode.UnprocessableEntity, "versao_expirada");
        await ConferirVersaoSoExpiradaAsync(vigente, versao);
    }

    [Fact(DisplayName = "O veredicto verificado que chega depois do prazo expira a versão, que não entra em vigor, e registra o documento")]
    public async Task Veredicto_DepoisDoPrazo_ExpiraARegistraODocumento()
    {
        (Envio vigente, Envio versao) = await VigenteEPendenteEmVerificacaoAsync();

        AtravessarOPrazo();
        DesfechoDoResultadoDaVersao desfecho = await RegistrarNoRelogioAsync(versao.DocumentoId);

        desfecho.Should().Be(DesfechoDoResultadoDaVersao.Aplicado);
        (await SituacaoNoBancoAsync(versao.DocumentoId)).Should().Be("VERIFICADO");
        (await SituacaoDaVersaoNoBancoAsync(versao.VersaoId)).Should().Be("EXPIRADA");
        (await VigenciasAsync(vigente.PerfilId)).Should().ContainSingle(v => v.Aberta && v.VersaoId == vigente.VersaoId);
    }

    [Fact(DisplayName = "O veredicto ignorado que chega depois do prazo grava a expiração")]
    public async Task VeredictoIgnorado_DepoisDoPrazo_GravaAExpiracao()
    {
        (_, Envio versao) = await VigenteEPendenteEmVerificacaoAsync();
        (await RegistrarNoRelogioAsync(versao.DocumentoId)).Should().Be(DesfechoDoResultadoDaVersao.Aplicado);
        (await SituacaoDaVersaoNoBancoAsync(versao.VersaoId)).Should().Be("PENDENTE");

        AtravessarOPrazo();
        DesfechoDoResultadoDaVersao desfecho = await RegistrarNoRelogioAsync(versao.DocumentoId);

        desfecho.Should().Be(DesfechoDoResultadoDaVersao.Ignorado);
        (await SituacaoDaVersaoNoBancoAsync(versao.VersaoId)).Should().Be("EXPIRADA");
    }

    private async Task<(Envio Vigente, Envio Versao)> VigenteEPendenteEmVerificacaoAsync()
    {
        await ResetarAsync();
        using HttpClient gestor = await GestorAsync();
        Envio vigente = await PerfilVigenteAsync(gestor, Consultar, Sensivel);
        Envio versao = await CriarVersaoAsync(gestor, vigente.PerfilId, Nome(), Consultar, Sensivel);
        await ConfirmarEnvioAsync(gestor, versao);
        await ExpirarEmAsync(versao, MargemDoPrazo);

        return (vigente, versao);
    }

    private async Task<DesfechoDoResultadoDaVersao> RegistrarNoRelogioAsync(Guid documentoId)
    {
        await using TransacaoRetidaDeTeste transacao = await TransacaoRetidaDeTeste.AbrirAsync(_host.Services);

        RegistroDoResultadoDaVersao registro = await transacao.Servicos.GetRequiredService<ResultadoDoDocumentoDaVersao>()
            .RegistrarAsync(ResultadoDe(documentoId, VeredictoDaVerificacao.Verificado), CancellationToken.None);
        await transacao.ConfirmarAsync();

        return registro.Desfecho;
    }

    private async Task<(Envio Vigente, Envio Versao)> VigenteEPendenteVerificadaAsync()
    {
        await ResetarAsync();
        using HttpClient gestor = await GestorAsync();
        Envio vigente = await PerfilVigenteAsync(gestor, Consultar, Sensivel);

        return (vigente, await PendenteVerificadaAsync(gestor, vigente.PerfilId, Consultar, Sensivel));
    }

    private async Task<(Envio Vigente, Envio Versao)> VigenteEPendenteVencidaAsync()
    {
        (Envio vigente, Envio versao) = await VigenteEPendenteVerificadaAsync();
        await ExpirarEmAsync(versao, MargemDoPrazo);

        return (vigente, versao);
    }

    private static async Task ConfirmarQuandoDuasEsperamAsync(TransacaoRetidaDeTeste trava)
    {
        await trava.AguardarBloqueioAsync(2);
        await trava.ConfirmarAsync();
    }

    private Task ExpirarEmAsync(Envio versao, TimeSpan prazo) =>
        ExecutarSqlAsync(
            "UPDATE autorizacao.versoes_do_perfil SET expira_em = {0} WHERE id = {1}", _relogio.GetUtcNow() + prazo, versao.VersaoId);

    private async Task<HttpResponseMessage> ChamarAtravessandoOPrazoAsync(Guid perfilId, Func<Task<HttpResponseMessage>> chamada)
    {
        await using TransacaoRetidaDeTeste trava = await TravarOPerfilAsync(perfilId);
        Task<HttpResponseMessage> disparada = chamada();
        await trava.AguardarBloqueioAsync();
        AtravessarOPrazo();
        await trava.ConfirmarAsync();

        return await disparada;
    }

    private void AtravessarOPrazo() => _relogio.Avancar(MargemDoPrazo + TimeSpan.FromSeconds(30));

    private async Task<TransacaoRetidaDeTeste> TravarOPerfilAsync(Guid perfilId)
    {
        TransacaoRetidaDeTeste trava = await TransacaoRetidaDeTeste.AbrirAsync(Fixture.Factory.Services);
        await trava.Servicos.GetRequiredService<UniPlusDbContext>().Database.ExecuteSqlRawAsync(
            "SELECT 1 FROM autorizacao.perfis WHERE id = {0} FOR UPDATE", perfilId);

        return trava;
    }

    private async Task<int> ExpirarAsync()
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();

        return await escopo.ServiceProvider.GetRequiredService<ExpiracaoDasVersoesPendentes>().ExecutarAsync(CancellationToken.None);
    }

    private async Task ConferirVersaoSoExpiradaAsync(Envio vigente, Envio versao)
    {
        (await SituacaoDaVersaoNoBancoAsync(versao.VersaoId)).Should().Be("EXPIRADA");
        (await DecisoesAsync(versao.VersaoId)).Should().BeEmpty();
        (await VigenciasAsync(vigente.PerfilId)).Should().ContainSingle(v => v.Aberta && v.VersaoId == vigente.VersaoId);
    }

    public void Dispose() => _host.Dispose();

    private protected override HttpClient NovoCliente() => _host.CreateClient();
}
