namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.CalculoPelaRotaDeTeste;

/// <summary>
/// O que pode e o que não pode acontecer no processo enquanto a classificação é calculada: quem só decide sobre o processo sem mudá-lo
/// passa; retificar, importar notas e calcular de novo são recusados; e o cálculo espera o envio e o cancelamento já em andamento.
/// </summary>
[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class OperacoesDuranteOCalculoTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string Marlene = "marlene.calculo";
    private readonly WebApplicationFactory<HostAssemblyMarker> _host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Fact(DisplayName = "Quem decide sobre o processo sem mudá-lo não espera o cálculo, nem com uma retificação já na fila")]
    public async Task TravarParaLeitura_CalculoEmAndamento_NaoEspera()
    {
        Cenario cenario = await PrepararComNotasAsync(fixture, Marlene);
        await using CalculoParadoDeTeste calculo = new(fixture);
        await calculo.PedirAsync(cenario, Marlene);
        await TravarParaLeituraSemEsperarAsync(cenario);
        await using TransacaoDoRepositorio retificacao = await TransacaoDoRepositorio.IniciarAsync(fixture.Factory.Services, EsperaPelaTravaNoHost.EsperaLonga);
        Task<ProcessoSeletivo?> naFila = retificacao.Processos.ObterParaRetificacaoAsync(cenario.Processo.ProcessoId);
        await ApoioDoBloqueioDaBanca.AguardarBloqueioAsync(fixture.ConnectionString, retificacao.Banco);

        await TravarParaLeituraSemEsperarAsync(cenario);

        await CorpoAsync(await calculo.ConcluirAsync(), HttpStatusCode.Created);
        (await naFila.WaitAsync(EsperaPelaTravaNoHost.EsperaLonga)).Should().NotBeNull("a retificação segue quando o cálculo termina");
    }

    [Fact(DisplayName = "Durante o cálculo, outro cálculo, a importação de notas e a retificação são recusados, e só o primeiro cálculo fica gravado")]
    public async Task OutrasOperacoes_CalculoEmAndamento_SaoRecusadas()
    {
        Cenario cenario = await PrepararComNotasAsync(fixture, Marlene);
        Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, cenario.Processo.ProcessoId);
        using HttpClient cliente = fixture.Factory.CreateClient();
        // Antes do cálculo: a aplicação recria gatilhos ao subir e esperaria a transação dele.
        _host.CreateClient().Dispose();
        await using CalculoParadoDeTeste calculo = new(fixture);
        await calculo.PedirAsync(cenario, Marlene);

        await DeveSerEsperaEsgotadaAsync(await PedirAsync(_host, cenario, Marlene));
        await DeveSerEsperaEsgotadaAsync(await ImportarAsync(cliente, cenario, ArquivoDoInepSintetico.Bytes([ArquivoDoInepSintetico.Linha(Pessoas[0], 1)])));
        await DeveSerEsperaEsgotadaAsync(await PublicacaoPeloEndpointDeTeste.RetificarAsync(cliente, cenario.Processo.ProcessoId, documento));

        await CorpoAsync(await calculo.ConcluirAsync(), HttpStatusCode.Created);
        (await GravadosAsync(fixture, cenario)).Should().ContainSingle();
        (await QuantidadeDeLotesAsync(cliente, cenario)).Should().Be(1);
        (await RetificacaoDeProcessoPublicadoDeTeste.VersoesAsync(fixture, cenario.Processo.ProcessoId)).Should().Be(1);
    }

    // O cálculo só é aceito com as inscrições encerradas, e o envio e o cancelamento, só com elas abertas: o que chega ao cálculo é o que
    // começou antes do fim do período e ainda não terminou. Aqui, uma transação com as travas deles e a gravação ainda não confirmada.
    [Theory(DisplayName = "O cálculo espera o envio e o cancelamento em andamento: a inscrição enviada entra nele, e a cancelada não")]
    [InlineData(SituacaoInscricao.Rascunho, SituacaoInscricao.Enviada, true)]
    [InlineData(SituacaoInscricao.Enviada, SituacaoInscricao.Cancelada, false)]
    public async Task Calcular_MudancaDaInscricaoEmAndamento_EsperaPorEla(SituacaoInscricao antes, SituacaoInscricao depois, bool entraNoCalculo)
    {
        Cenario cenario = await PrepararComNotasAsync(fixture, Marlene);
        (Guid outra, Guid mudada) = (cenario.Inscricoes[0], cenario.Inscricoes[1]);
        await NoBancoAsync(fixture, banco => MudarAsync(banco, mudada, antes));
        await using TransacaoDoRepositorio mudanca = await TransacaoDoRepositorio.IniciarAsync(fixture.Factory.Services);
        await mudanca.Processos.TravarParaMudarAInscricaoAsync(cenario.Processo.ProcessoId);
        await MudarAsync(mudanca.Banco, mudada, depois);

        Task<HttpResponseMessage> pedido = PedirAsync(EsperaPelaTravaNoHost.Derivar(_host), cenario, Marlene);
        await AguardarCalculoEsperandoAsync(mudanca.Pid);
        await mudanca.ConfirmarAsync();

        await CorpoAsync(await pedido.WaitAsync(EsperaPelaTravaNoHost.EsperaLonga), HttpStatusCode.Created);
        Guid[] esperadas = entraNoCalculo ? [outra, mudada] : [outra];
        (await GravadosAsync(fixture, cenario)).Should().ContainSingle().Which.Inscricoes.Select(static i => i.InscricaoId).Should().BeEquivalentTo(esperadas);
    }

    private async Task TravarParaLeituraSemEsperarAsync(Cenario cenario)
    {
        await using TransacaoDoRepositorio transacao = await TransacaoDoRepositorio.IniciarAsync(fixture.Factory.Services, RascunhosSemeadosParaTeste.EsperaCurta);
        await transacao.Processos.TravarParaLeituraAsync(cenario.Processo.ProcessoId);
    }

    private static async Task DeveSerEsperaEsgotadaAsync(HttpResponseMessage resposta)
    {
        JsonElement recusa = await CorpoAsync(resposta, HttpStatusCode.ServiceUnavailable);
        recusa.GetProperty("code").GetString().Should().Be("uniplus.concorrencia.espera_esgotada");
    }

    private static Task<int> MudarAsync(UniPlusDbContext banco, Guid inscricao, SituacaoInscricao situacao) =>
        banco.Inscricoes.Where(i => i.Id == inscricao).ExecuteUpdateAsync(s => s.SetProperty(static i => i.Situacao, situacao));

    private Task AguardarCalculoEsperandoAsync(int pidDaMudanca) => EsperaPorCondicao.AguardarAsync(
        async prazo => await EstadoDaRetificacaoNoBanco.SessoesEsperandoAsync(
            fixture.Factory.Services, pidDaMudanca, "%selecao.calculo_da_classificacao%", null, true, false, prazo) > 0,
        EsperaPelaTravaNoHost.EsperaLonga,
        static () => Task.FromResult("O cálculo não esperou a mudança da inscrição em andamento."));
}
