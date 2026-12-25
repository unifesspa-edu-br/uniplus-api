namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O encerramento de uma banca no host real, disputando com o encaminhamento de pessoas a ela.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class EncerramentoDaBancaNoHostTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "A banca que já recebeu uma pessoa não se encerra, e a recusa diz quantas esperam o resultado")]
    public async Task Encerrar_ComPessoaSemResultado_Recusa()
    {
        ConvocadosParaAsBancasDeTeste cenario = await ComUmaBancaProntaAsync(nameof(Encerrar_ComPessoaSemResultado_Recusa));
        await cenario.EncaminharAsync((await cenario.ConvocarAsync(1)).Single());

        (HttpStatusCode status, string corpo) = await EncerrarAsync(cenario, await ContaAsync());

        ConferirPendencia(status, corpo);
    }

    [Fact(DisplayName = "A banca encerrada não recebe mais ninguém")]
    public async Task Encaminhar_DepoisDoEncerramento_NinguemVai()
    {
        ConvocadosParaAsBancasDeTeste cenario = await ComUmaBancaProntaAsync(nameof(Encaminhar_DepoisDoEncerramento_NinguemVai));
        EnvioAConferir pessoa = (await cenario.ConvocarAsync(1)).Single();
        (HttpStatusCode status, string corpo) = await EncerrarAsync(cenario, await ContaAsync());
        status.Should().Be(HttpStatusCode.NoContent, corpo);

        await cenario.EncaminharAsync(pessoa);

        (await cenario.EncaminhamentosAsync(pessoa.ConvocacaoId)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Encerramento e encaminhamento ao mesmo tempo: ou a pessoa entra e impede o encerramento, ou a banca encerra sem ninguém")]
    public async Task Encerrar_DisputandoComOEncaminhamento_SoUmVence()
    {
        ConvocadosParaAsBancasDeTeste cenario = await ComUmaBancaProntaAsync(nameof(Encerrar_DisputandoComOEncaminhamento_SoUmVence));
        EnvioAConferir pessoa = (await cenario.ConvocarAsync(1)).Single();
        string conta = await ContaAsync();

        Task encaminhamento = cenario.EncaminharAsync(pessoa);
        Task<(HttpStatusCode Status, string Corpo)> encerramento = EncerrarAsync(cenario, conta);
        await Task.WhenAll(encaminhamento, encerramento);

        int recebidas = (await cenario.EncaminhamentosAsync(pessoa.ConvocacaoId)).Count;
        (HttpStatusCode status, string corpo) = await encerramento;
        status.Should().Be(recebidas == 0 ? HttpStatusCode.NoContent : HttpStatusCode.Conflict, corpo);
        (await EstaEncerradaAsync(cenario)).Should().Be(recebidas == 0);
    }

    [Fact(DisplayName = "O encerramento espera quem está encaminhando à banca e conta a pessoa que ele acabou de gravar")]
    public async Task Encerrar_DuranteOEncaminhamento_EsperaEContaAPessoa()
    {
        ConvocadosParaAsBancasDeTeste cenario = await ComUmaBancaProntaAsync(nameof(Encerrar_DuranteOEncaminhamento_EsperaEContaAPessoa));
        EnvioAConferir pessoa = (await cenario.ConvocarAsync(1)).Single();
        string conta = await ContaAsync();

        Task<(HttpStatusCode Status, string Corpo)> encerramento =
            await cenario.NoBancoAsync(db => EncerrarEnquantoEncaminhaAsync(db, cenario, pessoa, conta));

        (HttpStatusCode status, string corpo) = await encerramento;
        ConferirPendencia(status, corpo);
        (await EstaEncerradaAsync(cenario)).Should().BeFalse();
    }

    // Bloqueia a banca, espera o pedido de encerramento parar nela, grava a pessoa e libera. Devolve o pedido, ainda em andamento.
    private async Task<Task<(HttpStatusCode Status, string Corpo)>> EncerrarEnquantoEncaminhaAsync(
        UniPlusDbContext db, ConvocadosParaAsBancasDeTeste cenario, EnvioAConferir pessoa, string conta)
    {
        Task<(HttpStatusCode Status, string Corpo)> esperando;
        await using (IDbContextTransaction transacao = await db.Database.BeginTransactionAsync())
        {
            await new ComposicaoDaBancaRepository(db, Options.Create(new TravaDoProcessoOptions()))
                .TravarParaEncaminharAsync(pessoa.ProcessoSeletivoId, cenario.Bancas, default);
            esperando = EncerrarAsync(cenario, conta);
            await SessaoEsperandoBloqueio.AguardarBloqueadaPorAsync(fixture.Factory.Services, ApoioDoBloqueioDaBanca.PidDoBackend(db), "bancas");
            await IncluirEncaminhamentoAsync(db, cenario, pessoa);
            await transacao.CommitAsync();
        }

        return esperando;
    }

    // Grava a pessoa na banca e o cadastro dela, como o encaminhamento faz com a banca bloqueada.
    private static async Task IncluirEncaminhamentoAsync(UniPlusDbContext db, ConvocadosParaAsBancasDeTeste cenario, EnvioAConferir pessoa)
    {
        Guid versao = await db.Set<VersaoConfiguracao>().Where(gravada => gravada.ProcessoSeletivoId == pessoa.ProcessoSeletivoId)
            .Select(static gravada => gravada.Id).SingleAsync();
        ChamadaDosConvocados chamada = new(Guid.CreateVersion7(), NumeroDaChamada.Criar(1).Value!, pessoa.ProcessoSeletivoId, versao);
        EncaminhamentoDaConvocacao encaminhamento = EncaminhamentoDaConvocacao.Criar(
            chamada, new(pessoa.ConvocacaoId, pessoa.InscricaoId, "AC"), cenario.Bancas[0], cenario.Bancas[0], TimeProvider.System.GetUtcNow());
        db.AddRange(encaminhamento, AvaliacaoDaConvocacao.Do(encaminhamento));
        await db.SaveChangesAsync();
    }

    private async Task<ConvocadosParaAsBancasDeTeste> ComUmaBancaProntaAsync(string nome)
    {
        ConvocadosParaAsBancasDeTeste cenario = await ConvocadosParaAsBancasDeTeste.CriarAsync(fixture, nome, quantasBancas: 1);
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Automatica);
        await cenario.DesignarAsync(cenario.Bancas[0]);
        return cenario;
    }

    private async Task<string> ContaAsync()
    {
        string conta = Guid.NewGuid().ToString();
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, PermissaoSelecao.BancasDesignar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Cga.OrigemId));
        return conta;
    }

    private async Task<(HttpStatusCode Status, string Corpo)> EncerrarAsync(ConvocadosParaAsBancasDeTeste cenario, string conta)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri(cenario.RotaDoEncerramento(cenario.Bancas[0]), UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        return (resposta.StatusCode, await resposta.Content.ReadAsStringAsync());
    }

    internal static void ConferirPendencia(HttpStatusCode status, string corpo)
    {
        status.Should().Be(HttpStatusCode.Conflict, corpo);
        using JsonDocument documento = JsonDocument.Parse(corpo);
        (documento.RootElement.GetProperty("code").GetString(), documento.RootElement.GetProperty("detail").GetString())
            .Should().Be(("uniplus.selecao.cadastro_de_bancas.banca_com_pendencias", "A banca ainda tem 1 pessoa sem resultado."));
    }

    private static Task<bool> EstaEncerradaAsync(ConvocadosParaAsBancasDeTeste cenario)
    {
        Guid banca = cenario.Bancas[0];
        return cenario.NoBancoAsync(db => db.CadastrosDasBancas.AnyAsync(cadastro => cadastro.Id == banca && cadastro.EncerradaEm != null));
    }
}
