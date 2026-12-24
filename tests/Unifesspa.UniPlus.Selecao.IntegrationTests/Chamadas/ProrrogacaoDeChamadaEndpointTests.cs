namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Chamadas;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static CenarioDaPublicacaoDeChamada;

/// <summary>O adiamento do fim do envio de uma chamada publicada, pela rota do Ingresso.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ProrrogacaoDeChamadaEndpointTests(CascadingFixture fixture)
{
    private const string Motivo = "Indisponibilidade do sistema durante o período de envio.";

    private static readonly DateTimeOffset FimPublicado = Agora.AddDays(25);
    private static readonly DateTimeOffset NovoFim = Agora.AddDays(28);

    [Fact(DisplayName = "POST adia o fim do envio e registra quem adiou; a mesma chave não registra de novo")]
    public async Task Post_FimPosterior_201RegistraUmaVez()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "adiamento");
        Guid chamada = await cenario.PublicarConsultadaAsync();
        string chave = Guid.CreateVersion7().ToString("N");

        using HttpResponseMessage primeira = await cenario.ProrrogarAsync(chamada, Pedido(NovoFim), chave);
        using HttpResponseMessage repetida = await cenario.ProrrogarAsync(chamada, Pedido(NovoFim), chave);

        primeira.StatusCode.Should().Be(HttpStatusCode.Created, await primeira.Content.ReadAsStringAsync());
        repetida.StatusCode.Should().Be(HttpStatusCode.Created);
        JsonElement corpo = await primeira.Content.ReadFromJsonAsync<JsonElement>();
        corpo.GetProperty("fimAnterior").GetDateTimeOffset().Should().Be(FimPublicado);
        corpo.GetProperty("fimDoEnvio").GetDateTimeOffset().Should().Be(NovoFim);
        await ConferirAdiamentoGravadoAsync(cenario, chamada);
        await ConferirLeituraPelosOutrosModulosAsync(cenario, chamada);
    }

    private static async Task ConferirLeituraPelosOutrosModulosAsync(CenarioDaPublicacaoDeChamada cenario, Guid chamada)
    {
        await using AsyncServiceScope escopo = cenario.Servicos.CreateAsyncScope();
        IChamadasPublicadasReader leitor = escopo.ServiceProvider.GetRequiredService<IChamadasPublicadasReader>();

        ChamadaPublicadaView lida = (await leitor.DoProcessoAsync(cenario.Publicado.ProcessoId, CancellationToken.None))
            .Should().ContainSingle().Subject;

        lida.ChamadaId.Should().Be(chamada);
        lida.Numero.Should().Be(1);
        lida.InicioDoEnvio.Should().BeBefore(FimPublicado, "o adiamento só muda o fim");
        lida.FimDoEnvio.Should().Be(NovoFim);
    }

    private static async Task ConferirAdiamentoGravadoAsync(CenarioDaPublicacaoDeChamada cenario, Guid chamada)
    {
        (await cenario.ChamadasAsync()).Should().ContainSingle().Which.PeriodoDeEnvio.Fim.Should().Be(NovoFim);
        ProrrogacaoDaChamada registro = (await cenario.ProrrogacoesAsync(chamada)).Should().ContainSingle().Subject;
        registro.Motivo.Should().Be(Motivo);
        registro.ProrrogadoPor.Should().Be(ContaComPermissao);
        registro.ProrrogadoEm.Should().Be(Agora);
    }

    [Fact(DisplayName = "POST recusa fim não posterior e motivo em branco juntos, e não muda nada")]
    public async Task Post_FimAnteriorESemMotivo_422ComAsDuasCausas()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "adiamento recusado");
        Guid chamada = await cenario.PublicarConsultadaAsync();

        using HttpResponseMessage resposta = await cenario.ProrrogarAsync(chamada, Pedido(FimPublicado, " "));

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await RecusaLida.DeAsync(resposta)).Causas.Select(c => (c.Codigo, c.Campo)).Should().BeEquivalentTo(
        [
            ("uniplus.ingresso.chamada.novo_fim_invalido", "fimDoEnvio"),
            ("uniplus.ingresso.chamada.motivo_da_prorrogacao_invalido", "motivo"),
        ]);
        (await cenario.ProrrogacoesAsync(chamada)).Should().BeEmpty();
    }

    [Fact(DisplayName = "POST depois do fim do envio é recusado: o prazo encerrado não se reabre")]
    public async Task Post_EnvioTerminado_422()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "envio encerrado");
        Guid chamada = await cenario.PublicarConsultadaAsync();
        cenario.Publicado.Relogio!.SetUtcNow(FimPublicado);

        using HttpResponseMessage resposta = await cenario.ProrrogarAsync(chamada, Pedido(NovoFim));

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await RecusaLida.DeAsync(resposta)).Codigos.Should().Equal("uniplus.ingresso.chamada.envio_encerrado");
        (await cenario.ProrrogacoesAsync(chamada)).Should().BeEmpty();
    }

    [Fact(DisplayName = "POST de chamada que a fase não tem é 404, e sem permissão responde o 404 da fase")]
    public async Task Post_ChamadaInexistenteOuSemPermissao_404()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "adiamento sem alvo");
        Guid chamada = await cenario.PublicarConsultadaAsync();

        using HttpResponseMessage inexistente = await cenario.ProrrogarAsync(Guid.CreateVersion7(), Pedido(NovoFim));
        using HttpResponseMessage semPermissao = await cenario.ProrrogarAsync(
            chamada, Pedido(NovoFim), conta: "conta-sem-permissao");

        inexistente.StatusCode.Should().Be(HttpStatusCode.NotFound);
        JsonElement recusa = await inexistente.Content.ReadFromJsonAsync<JsonElement>();
        recusa.GetProperty("code").GetString().Should().Be("uniplus.ingresso.chamada.nao_encontrada");
        semPermissao.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await cenario.ProrrogacoesAsync(chamada)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Dois adiamentos simultâneos: o segundo espera o primeiro e é conferido contra o fim novo")]
    public async Task Post_DoisAdiamentosAoMesmoTempo_UmGravaEOOutroEConferidoDepois()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "adiamento em disputa");
        Guid chamada = await cenario.PublicarConsultadaAsync();
        cenario.Retencao.Armar();
        Task<HttpResponseMessage> primeiro = cenario.ProrrogarAsync(chamada, Pedido(NovoFim));
        int pid = await cenario.Retencao.AguardarRetidaAsync();

        Task<HttpResponseMessage> segundo = cenario.ProrrogarAsync(chamada, Pedido(NovoFim));
        await cenario.AguardarEsperaAsync(pid, "%selecao.processos_seletivos%");
        cenario.Retencao.Liberar();

        using HttpResponseMessage vencedor = await primeiro;
        using HttpResponseMessage perdedor = await segundo;
        await ConferirSoOPrimeiroGravadoAsync(cenario, chamada, vencedor, perdedor);
    }

    private static async Task ConferirSoOPrimeiroGravadoAsync(
        CenarioDaPublicacaoDeChamada cenario, Guid chamada, HttpResponseMessage primeiro, HttpResponseMessage segundo)
    {
        primeiro.StatusCode.Should().Be(HttpStatusCode.Created);
        (await RecusaLida.DeAsync(segundo)).Codigos.Should().Equal("uniplus.ingresso.chamada.novo_fim_invalido");
        (await cenario.ProrrogacoesAsync(chamada)).Should().ContainSingle();
    }

    [Fact(DisplayName = "POST com o processo preso por quem lê o prazo responde 503 sem gravar nada")]
    public async Task Post_ProcessoEmLeitura_503()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "adiamento com espera");
        Guid chamada = await cenario.PublicarConsultadaAsync();
        await using NpgsqlConnection leitura = await cenario.SegurarProcessoParaLeituraAsync();

        using HttpResponseMessage resposta = await cenario.ProrrogarAsync(chamada, Pedido(NovoFim));

        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, await resposta.Content.ReadAsStringAsync());
        (await cenario.ProrrogacoesAsync(chamada)).Should().BeEmpty();
    }

    private static async Task ConferirTravaDoPrazoAsync(CenarioDaPublicacaoDeChamada cenario)
    {
        Func<Task> lerOPrazo = () => cenario.ConsultarProcessoAsync(
            "SELECT 1 FROM selecao.processos_seletivos WHERE id = @id FOR SHARE NOWAIT");
        Func<Task> gravarLinhaFilha = () => cenario.ConsultarProcessoAsync(
            "SELECT 1 FROM selecao.processos_seletivos WHERE id = @id FOR KEY SHARE NOWAIT");

        (await lerOPrazo.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(PostgresErrorCodes.LockNotAvailable);
        await gravarLinhaFilha.Should().NotThrowAsync();
    }

    [Fact(DisplayName = "Enquanto o adiamento grava, quem lê o prazo espera e quem só grava linha do processo segue")]
    public async Task Post_AdiamentoEmCurso_BarraQuemLeOPrazo()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "adiamento em curso");
        Guid chamada = await cenario.PublicarConsultadaAsync();
        cenario.Retencao.Armar();
        Task<HttpResponseMessage> adiamento = cenario.ProrrogarAsync(chamada, Pedido(NovoFim));
        await cenario.Retencao.AguardarRetidaAsync();

        await ConferirTravaDoPrazoAsync(cenario);
        cenario.Retencao.Liberar();
        using HttpResponseMessage adiada = await adiamento;
        adiada.StatusCode.Should().Be(HttpStatusCode.Created, await adiada.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "A publicação de outra chamada da mesma fase espera o adiamento em curso, e as duas gravam")]
    public async Task Post_PublicacaoDuranteOAdiamento_EsperaEGrava()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "publicação durante adiamento");
        Guid segunda = await cenario.SemearChamadaAsync(2, cenario.SegundaInscricaoId);
        object pedido = CenarioDaPublicacaoDeChamada.Pedido(1, await cenario.ResumoAsync());
        cenario.Retencao.Armar();
        Task<HttpResponseMessage> adiamento = cenario.ProrrogarAsync(segunda, Pedido(NovoFim));
        int pid = await cenario.Retencao.AguardarRetidaAsync();
        Task<HttpResponseMessage> publicacao = cenario.PublicarAsync(pedido);
        await cenario.AguardarEsperaAsync(pid, "%selecao.processos_seletivos%");
        cenario.Retencao.Liberar();
        using HttpResponseMessage adiada = await adiamento;
        using HttpResponseMessage publicada = await publicacao;
        adiada.StatusCode.Should().Be(HttpStatusCode.Created, await adiada.Content.ReadAsStringAsync());
        publicada.StatusCode.Should().Be(HttpStatusCode.Created, await publicada.Content.ReadAsStringAsync());
        (await cenario.ChamadasAsync()).Select(c => c.PeriodoDeEnvio.Fim).Should().Equal(FimPublicado, NovoFim);
    }

    [Fact(DisplayName = "Adiar o fim do envio exige só a permissão de publicar")]
    public async Task Post_SoComPublicar_201()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "adiamento sem consultar");
        Guid chamada = await cenario.PublicarConsultadaAsync();
        await cenario.ConcederNaUnidadeDaFaseAsync("conta-que-so-adia", "ingresso:chamadas:publicar");

        using HttpResponseMessage resposta = await cenario.ProrrogarAsync(
            chamada, Pedido(NovoFim), conta: "conta-que-so-adia");

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "POST por outra fase responde que a chamada não existe")]
    public async Task Post_ChamadaDeOutraFase_404()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "adiamento de outra fase");
        Guid chamada = await cenario.PublicarConsultadaAsync();

        using HttpResponseMessage resposta = await cenario.ProrrogarAsync(
            chamada, Pedido(NovoFim), faseId: cenario.OutraFaseId);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, await resposta.Content.ReadAsStringAsync());
        (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()
            .Should().Be("uniplus.ingresso.chamada.nao_encontrada");
    }

    [Theory(DisplayName = "O banco recusa alterar e apagar o registro do adiamento")]
    [InlineData("UPDATE ingresso.prorrogacoes_da_chamada SET motivo = 'outro'")]
    [InlineData("DELETE FROM ingresso.prorrogacoes_da_chamada")]
    [InlineData("TRUNCATE ingresso.prorrogacoes_da_chamada")]
    public async Task Banco_RegistroDoAdiamento_SoRecebeInclusao(string comando)
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "registro imutável");
        Guid chamada = await cenario.PublicarConsultadaAsync();
        using HttpResponseMessage adiada = await cenario.ProrrogarAsync(chamada, Pedido(NovoFim));
        adiada.StatusCode.Should().Be(HttpStatusCode.Created, await adiada.Content.ReadAsStringAsync());

        Func<Task> alterar = () => cenario.ExecutarNoBancoAsync(comando);

        (await alterar.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(PostgresErrorCodes.RestrictViolation);
    }

    private static object Pedido(DateTimeOffset fimDoEnvio, string motivo = Motivo) => new { fimDoEnvio, motivo };
}
