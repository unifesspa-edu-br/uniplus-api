namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoRecebimentoDeRetornoDeTeste;
using static Unifesspa.UniPlus.Testes.Compartilhado.ArquivoDoInepSintetico;

[Collection(CascadingCollection.Name)]
public sealed class RecebimentoDoRetornoPorParteEndpointTests(CascadingFixture fixture)
{
    private readonly ApoioDaImportacaoDeNotasDeTeste _apoio = new(fixture);
    private readonly ApoioDoRecebimentoDeRetornoDeTeste _registros = new(fixture);

    [Fact]
    public async Task Importar_PrimeiroRetornoDaParte_RegistraLoteEAutoria()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient client = fixture.Factory.CreateClient();
        Guid envio = await cenario.EnvioAsync();
        using HttpResponseMessage resposta = await ImportarAsync(client, cenario, Arquivo(0));
        (Guid lote, Guid id) = await ConferirRespostaAsync(resposta, HttpStatusCode.Created, envio, true, true);
        resposta.Headers.Location!.ToString().Should().EndWith(lote.ToString());
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        RecebimentoDeParteDoEnvio recebido = await banco.RecebimentosDePartesDoEnvio.SingleAsync(r => r.Id == id);
        recebido.ImportacaoId.Should().Be(lote);
        recebido.GeracaoDeEnvioId.Should().Be(envio);
        recebido.NumeroDaParte.Should().Be(1);
        recebido.RecebidoPor.Should().Be("test-user-id");
        recebido.RecebidoPorNome.Should().Be("Test User");
    }

    [Fact]
    public async Task Importar_MesmoArquivoNaMesmaParte_NaoRegistraNovamenteNemAlteraNotas()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient client = fixture.Factory.CreateClient();
        Guid envio = await cenario.EnvioAsync();
        using HttpResponseMessage primeiro = await ImportarAsync(client, cenario, Arquivo(0));
        (Guid Lote, Guid Recebimento) original = await ConferirRespostaAsync(primeiro, HttpStatusCode.Created, envio, true, true);
        (Guid[] Lotes, Guid[] Recebimentos, Guid[] Lancamentos, IReadOnlyList<LancamentoVigente> Notas) antes = await _registros.RegistrosAsync(cenario);
        using HttpResponseMessage repetido = await ImportarAsync(client, cenario, Arquivo(0));
        (Guid Lote, Guid Recebimento) resultado = await ConferirRespostaAsync(repetido, HttpStatusCode.OK, envio, false, true);
        resultado.Should().Be(original);
        (await _registros.RegistrosAsync(cenario)).Should().BeEquivalentTo(antes);
        antes.Lotes.Should().HaveCount(1);
        antes.Recebimentos.Should().HaveCount(1);
        antes.Notas.Should().HaveCount(5);
    }

    [Fact]
    public async Task Importar_ArquivoJaImportadoNoNovoEnvio_RegistraSomenteRecebimento()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient client = fixture.Factory.CreateClient();
        Guid primeiroEnvio = await cenario.EnvioAsync();
        using HttpResponseMessage primeiro = await ImportarAsync(client, cenario, Arquivo(0));
        (Guid Lote, Guid Recebimento) original = await ConferirRespostaAsync(primeiro, HttpStatusCode.Created, primeiroEnvio, true, true);
        (Guid[] Lotes, Guid[] Recebimentos, Guid[] Lancamentos, IReadOnlyList<LancamentoVigente> Notas) antes = await _registros.RegistrosAsync(cenario);
        Guid novoEnvio = await cenario.GerarOutroEnvioAsync();
        using HttpResponseMessage segundo = await ImportarNaParteAsync(client, cenario, Arquivo(0), novoEnvio);
        (Guid Lote, Guid Recebimento) resultado = await ConferirRespostaAsync(segundo, HttpStatusCode.Created, novoEnvio, true, true);
        resultado.Lote.Should().Be(original.Lote);
        resultado.Recebimento.Should().NotBe(original.Recebimento);
        (Guid[] Lotes, Guid[] Recebimentos, Guid[] Lancamentos, IReadOnlyList<LancamentoVigente> Notas) depois = await _registros.RegistrosAsync(cenario);
        ConferirApenasRecebimentoNovo(antes, depois);
    }

    [Fact]
    public async Task Importar_EnvioSuperado_RecusaArquivoNovoEAceitaRepeticaoSemEfeito()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient client = fixture.Factory.CreateClient();
        Guid envio = await cenario.EnvioAsync();
        using HttpResponseMessage primeiro = await ImportarAsync(client, cenario, Arquivo(0));
        (Guid Lote, Guid Recebimento) original = await ConferirRespostaAsync(primeiro, HttpStatusCode.Created, envio, true, true);
        await cenario.GerarOutroEnvioAsync();
        (Guid[] Lotes, Guid[] Recebimentos, Guid[] Lancamentos, IReadOnlyList<LancamentoVigente> Notas) antes = await _registros.RegistrosAsync(cenario);
        using HttpResponseMessage novo = await ImportarNaParteAsync(client, cenario, Bytes([Linha(Pessoas[0], 1, ["700", "700", "700", "700", "700"])]), envio);
        novo.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await CodigoAsync(novo)).Should().Be("uniplus.selecao.notas_do_enem.retorno_de_envio_superado");
        using HttpResponseMessage repetido = await ImportarAsync(client, cenario, Arquivo(0));
        (await ConferirRespostaAsync(repetido, HttpStatusCode.OK, envio, false, false)).Should().Be(original);
        (await _registros.RegistrosAsync(cenario)).Should().BeEquivalentTo(antes);
    }
    private static void ConferirApenasRecebimentoNovo(
        (Guid[] Lotes, Guid[] Recebimentos, Guid[] Lancamentos, IReadOnlyList<LancamentoVigente> Notas) antes,
        (Guid[] Lotes, Guid[] Recebimentos, Guid[] Lancamentos, IReadOnlyList<LancamentoVigente> Notas) depois)
    {
        depois.Lotes.Should().BeEquivalentTo(antes.Lotes);
        depois.Lancamentos.Should().BeEquivalentTo(antes.Lancamentos);
        depois.Notas.Should().BeEquivalentTo(antes.Notas);
        depois.Recebimentos.Should().HaveCount(2).And.Contain(antes.Recebimentos);
    }

}
