namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

[Collection(Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos.ColecaoInstantesEmResiduo.Name)]
public sealed class EnvioDeArquivoNaCorrecaoEndpointTests(Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos.InstantesEmResiduoFixture fixture)
{
    private readonly ApoioDaInscricaoEnviadaNoEndpoint _apoio = new(fixture);
    [Fact]
    public async Task IniciarEnvio_FormularioEnviado_CriaCorrecaoEPreservaEnviado()
    {
        (Guid processo, Guid exigencia) = await _apoio.PrepararInscricaoEnviadaAsync();
        string antes = _apoio.ConteudoEnviado(processo);
        using HttpResponseMessage resposta = await _apoio.Processo.IniciarAsync(processo, exigencia);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        _apoio.ConteudoEnviado(processo).Should().Be(antes);
        _apoio.ConferirArquivoDaCorrecao(processo);
    }

    [Fact]
    public async Task ConfirmarEnvio_ArquivoDaCorrecao_PreservaEnviadoEPermiteDownload()
    {
        (Guid processo, Guid exigencia) = await _apoio.PrepararInscricaoEnviadaAsync();
        string antes = _apoio.ConteudoEnviado(processo);
        Guid arquivoId = await _apoio.IniciarEConfirmarCorrecaoAsync(processo, exigencia);
        await _apoio.VerificarArquivoAsync(arquivoId);
        _apoio.ConteudoEnviado(processo).Should().Be(antes);
        using HttpResponseMessage acesso = await _apoio.EnviarAoArquivoAsync(HttpMethod.Get, processo, $"arquivos/{arquivoId}/acesso", null);
        acesso.StatusCode.Should().Be(HttpStatusCode.OK, await acesso.Content.ReadAsStringAsync());
        (await acesso.Content.ReadAsStringAsync()).Should().Contain("aaaaaaaa");
    }

    [Fact]
    public async Task IniciarEnvio_PrazoEncerradoEFormatoInvalido_RecusaNaOrdem()
    {
        (Guid processo, Guid exigencia) = await _apoio.PrepararInscricaoEnviadaAsync();
        fixture.Factory.Relogio.ParaNo(new DateTimeOffset(2027, 3, 21, 12, 0, 0, TimeSpan.Zero));
        using HttpResponseMessage resposta = await _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Post, processo,
            new { exigenciaId = exigencia, tipoDeMidia = "image/png", tamanhoBytes = 1024 }, false);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        int prazo = corpo.IndexOf("uniplus.selecao.formulario_processo.envio_fora_do_prazo", StringComparison.Ordinal);
        int formato = corpo.IndexOf("uniplus.selecao.documento_da_inscricao.formato_nao_aceito_pela_exigencia", StringComparison.Ordinal);
        prazo.Should().BeGreaterThanOrEqualTo(0);
        formato.Should().BeGreaterThan(prazo);
    }


}
