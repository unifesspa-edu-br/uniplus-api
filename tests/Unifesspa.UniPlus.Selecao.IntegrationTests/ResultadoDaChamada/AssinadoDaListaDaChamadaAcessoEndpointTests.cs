namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using System.Net;
using System.Security.Cryptography;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed partial class AssinadoDaListaDaChamadaEndpointTests
{
    private const string SemPublicar = "conta-que-consulta-dados-sem-publicar";
    private const string SemIdentificadores = "conta-que-publica-e-consulta-sensiveis";
    private const string SemSensiveis = "conta-que-publica-e-consulta-identificadores";

    private static readonly string Publicar = PermissaoSelecao.DocumentosDaFasePublicar.Codigo;
    private static readonly string Identificadores = PermissaoSelecao.DadosIdentificadoresConsultar.Codigo;
    private static readonly string Sensiveis = PermissaoSelecao.DadosSensiveisConsultar.Codigo;

    [Fact(DisplayName = "Quem pode publicar e consultar os dados recebe o endereço do assinado, e a leitura fica registrada uma vez para cada pessoa da lista")]
    public async Task Abrir_AssinadoConfirmado_RegistraCadaInscricaoEEntregaOArquivo()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(1, 3, 3);
        (Guid documento, Guid pdf, Guid assinado) = await PrepararAssinadoAsync(convocados);

        using HttpResponseMessage resposta = await AbrirAsync(Endereco(convocados.Chamada.Id, documento, pdf, assinado));

        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        JsonElement acesso = await CorpoAsync(resposta, HttpStatusCode.OK);
        await ConferirArquivoEntregueAsync(acesso);
        ConferirLeituras(convocados);
    }

    private static async Task ConferirArquivoEntregueAsync(JsonElement acesso)
    {
        string url = acesso.GetProperty("url").GetString() ?? throw new InvalidOperationException("Endereço não informado.");
        url.Should().Contain("assinado-lista-chamada-definitivo/");
        acesso.GetProperty("expiraEm").GetDateTimeOffset()
            .Should().Be(PublicacaoDoResultadoNoHostDeTeste.Agora.Add(ObterAcessoDocumentoAPublicarQueryHandler.TtlLeitura));
        using HttpClient cliente = new();
        (await cliente.GetByteArrayAsync(new Uri(url))).Should().Equal(Pdf);
    }

    [Theory(DisplayName = "Sem uma das três permissões o assinado responde 404 com a recusa própria, e só a negativa fica registrada")]
    [InlineData(SemPublicar, "uniplus.selecao.resultado_da_chamada.nao_encontrado")]
    [InlineData(SemIdentificadores, "uniplus.selecao.processo_seletivo.nao_encontrado")]
    [InlineData(SemSensiveis, "uniplus.selecao.processo_seletivo.nao_encontrado")]
    public async Task Abrir_SemUmaPermissao_NaoEncontrado(string conta, string codigo)
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(1, 1, 1);
        (Guid documento, Guid pdf, Guid assinado) = await PrepararAssinadoAsync(convocados);

        using HttpResponseMessage resposta = await AbrirAsync(Endereco(convocados.Chamada.Id, documento, pdf, assinado), conta);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ResultadoDaChamadaNoHostDeTeste.RecusaAsync(resposta)).Codigo.Should().Be(codigo);
        LeiturasDasInscricoes().Should().BeEmpty();
        Negativas().Should().Equal(NegativaEsperada(conta));
    }

    [Fact(DisplayName = "Quem está inscrito no processo é recusado com 403, sem registro de leitura nem endereço do assinado")]
    public async Task Abrir_InscritaNoProcesso_Impedido()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(1, 1, 1);
        (Guid documento, Guid pdf, Guid assinado) = await PrepararAssinadoAsync(convocados);
        await _dados.InscreverAsync(ResultadoDaChamadaNoHostDeTeste.PublicaNoCga);

        using HttpResponseMessage resposta = await AbrirAsync(Endereco(convocados.Chamada.Id, documento, pdf, assinado));

        JsonElement recusa = await CorpoAsync(resposta, HttpStatusCode.Forbidden);
        recusa.GetProperty("code").GetString().Should().Be("uniplus.auth.impedido_por_inscricao_no_processo");
        recusa.GetRawText().Should().NotContain("assinado-lista-chamada-definitivo");
        LeiturasDasInscricoes().Should().BeEmpty();
    }

    [Fact(DisplayName = "O documento de outra chamada responde 404 ao abrir o assinado, sem registro de leitura")]
    public async Task Abrir_DocumentoDeOutraChamada_NaoEncontrado()
    {
        ConvocadosDaChamadaDeTeste primeira = await _publicacao.ConvocarAsync(1, 1, 1);
        ConvocadosDaChamadaDeTeste outra = await _publicacao.ConvocarAsync(2, 1, 1);
        (Guid documento, Guid pdf, Guid assinado) = await PrepararAssinadoAsync(primeira);

        using HttpResponseMessage resposta = await AbrirAsync(Endereco(outra.Chamada.Id, documento, pdf, assinado));

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ResultadoDaChamadaNoHostDeTeste.RecusaAsync(resposta)).Codigo.Should().Be(ResultadoDaChamadaNoHostDeTeste.NaoEncontrado);
        LeiturasDasInscricoes().Should().BeEmpty();
    }

    [Fact(DisplayName = "O assinado de outra lista responde 404 como processo não encontrado, sem registro de leitura")]
    public async Task Abrir_AssinadoDeOutroPdf_NaoEncontrado()
    {
        ConvocadosDaChamadaDeTeste primeira = await _publicacao.ConvocarAsync(1, 1, 1);
        ConvocadosDaChamadaDeTeste segunda = await _publicacao.ConvocarAsync(2, 1, 1);
        (_, _, Guid assinado) = await PrepararAssinadoAsync(primeira);
        (Guid outroDocumento, Guid outroPdf, _) = await PrepararListaAsync(segunda.Chamada.Id, [segunda.Pessoas[0].InscricaoId]);

        using HttpResponseMessage resposta = await AbrirAsync(Endereco(segunda.Chamada.Id, outroDocumento, outroPdf, assinado));

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ResultadoDaChamadaNoHostDeTeste.RecusaAsync(resposta)).Codigo
            .Should().Be("uniplus.selecao.processo_seletivo.nao_encontrado");
        LeiturasDasInscricoes().Should().BeEmpty();
    }

    [Fact(DisplayName = "O envio ainda não confirmado responde 422 nao_confirmado, sem registro de leitura")]
    public async Task Abrir_EnvioPendente_NaoConfirmado()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(1, 1, 1);
        (Guid documento, Guid pdf, _) = await PrepararListaAsync(convocados.Chamada.Id, [convocados.Pessoas[0].InscricaoId]);
        string rota = RotaAssinado(convocados.Chamada.Id, documento, pdf);
        Guid pendente = await IniciarAsync(rota);

        using HttpResponseMessage resposta = await AbrirAsync($"{rota}/{pendente}/acesso");

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await ResultadoDaChamadaNoHostDeTeste.RecusaAsync(resposta)).Codigo
            .Should().Be("uniplus.selecao.documento_a_publicar.nao_confirmado");
        LeiturasDasInscricoes().Should().BeEmpty();
    }

    [Fact(DisplayName = "O documento substituído não abre o assinado e responde 422 documento_nao_gerado, sem registro de leitura")]
    public async Task Abrir_DocumentoSubstituido_DocumentoNaoGerado()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(1, 1, 1);
        (Guid documento, Guid pdf, Guid assinado) = await PrepararAssinadoAsync(convocados);
        await EncerrarPorNovaEmissaoAsync(documento);

        using HttpResponseMessage resposta = await AbrirAsync(Endereco(convocados.Chamada.Id, documento, pdf, assinado));

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await ResultadoDaChamadaNoHostDeTeste.RecusaAsync(resposta)).Codigo
            .Should().Be("uniplus.selecao.documento_do_resultado.documento_nao_gerado");
        LeiturasDasInscricoes().Should().BeEmpty();
    }

    [Fact(DisplayName = "A planilha da lista não abre como assinado e responde 404 como arquivo inexistente")]
    public async Task Abrir_Planilha_NaoEncontrado()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(1, 1, 1);
        (Guid documento, _, Guid planilha) = await PrepararListaAsync(convocados.Chamada.Id, [convocados.Pessoas[0].InscricaoId]);

        using HttpResponseMessage resposta = await AbrirAsync(Endereco(convocados.Chamada.Id, documento, planilha, Guid.CreateVersion7()));

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ResultadoDaChamadaNoHostDeTeste.RecusaAsync(resposta)).Codigo
            .Should().Be("uniplus.selecao.processo_seletivo.nao_encontrado");
        LeiturasDasInscricoes().Should().BeEmpty();
    }

    [Fact(DisplayName = "Quando a leitura não pode ser registrada, a abertura do assinado responde 503, sem o endereço")]
    public async Task Abrir_RegistroNaoGravado_NaoEntregaOEndereco()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(1, 1, 1);
        (Guid documento, Guid pdf, Guid assinado) = await PrepararAssinadoAsync(convocados);
        await using WebApplicationFactory<HostAssemblyMarker> semRegistro = _host.WithWebHostBuilder(static builder =>
            builder.ConfigureTestServices(static servicos =>
                servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IRegistroOperacionalRestrito, RegistroQueFalha>())));

        using HttpResponseMessage resposta = await AbrirAsync(Endereco(convocados.Chamada.Id, documento, pdf, assinado),
            host: semRegistro);

        JsonElement recusa = await CorpoAsync(resposta, HttpStatusCode.ServiceUnavailable);
        recusa.GetProperty("code").GetString().Should().Be("uniplus.autorizacao.registro_de_acesso.falha_ao_gravar");
        recusa.GetRawText().Should().NotContain("assinado-lista-chamada-definitivo");
    }

    private static string NegativaEsperada(string conta) => conta switch
    {
        SemPublicar => $"{SemPublicar}:{Publicar}",
        SemIdentificadores => $"{SemIdentificadores}:{Identificadores}",
        _ => $"{SemSensiveis}:{Sensiveis}",
    };

    private async Task ConcederExtrasAsync()
    {
        await _dados.ConcederAsync(SemPublicar, UnidadesDeTeste.Cga.OrigemId,
            PermissaoSelecao.DadosIdentificadoresConsultar, PermissaoSelecao.DadosSensiveisConsultar);
        await _dados.ConcederAsync(SemIdentificadores, UnidadesDeTeste.Cga.OrigemId,
            PermissaoSelecao.DocumentosDaFasePublicar, PermissaoSelecao.DadosSensiveisConsultar);
        await _dados.ConcederAsync(SemSensiveis, UnidadesDeTeste.Cga.OrigemId,
            PermissaoSelecao.DocumentosDaFasePublicar, PermissaoSelecao.DadosIdentificadoresConsultar);
    }

    private string Endereco(Guid chamadaId, Guid documentoId, Guid arquivoId, Guid assinadoId) =>
        $"{RotaAssinado(chamadaId, documentoId, arquivoId)}/{assinadoId}/acesso";

    private async Task<(Guid DocumentoId, Guid PdfId, Guid AssinadoId)> PrepararAssinadoAsync(ConvocadosDaChamadaDeTeste convocados)
    {
        (Guid documento, Guid pdf, _) = await PrepararListaAsync(convocados.Chamada.Id,
            [.. convocados.Pessoas.Select(static pessoa => pessoa.InscricaoId)]);
        return (documento, pdf, await AssinadoConfirmadoAsync(convocados.Chamada.Id, documento, pdf));
    }

    private async Task<Guid> AssinadoConfirmadoAsync(Guid chamadaId, Guid documento, Guid pdf)
    {
        string rota = RotaAssinado(chamadaId, documento, pdf);
        JsonElement inicio = await CorpoAsync(await EnviarAsync(HttpMethod.Post, rota), HttpStatusCode.Created);
        Guid id = inicio.GetProperty("id").GetGuid();
        string url = inicio.GetProperty("urlUpload").GetString() ?? throw new InvalidOperationException("Endereço não informado.");
        string etag = await EnvioDoDocumentoAPublicar.EnviarAsync(new Uri(url), Pdf);
        await CorpoAsync(await EnviarAsync(HttpMethod.Post, $"{rota}/{id}/confirmacao", new { etag }), HttpStatusCode.OK);
        await ConfirmarVerificacaoAsync(id);
        return id;
    }

    private Task<bool> ConfirmarVerificacaoAsync(Guid assinadoId) => _dados.NoBancoAsync(async db =>
    {
        DocumentoAPublicar assinado = await db.Set<DocumentoAPublicar>().SingleAsync(item => item.Id == assinadoId);
        await _armazenamento.GravarVerificadoAsync(assinado.ChaveDefinitivaPrevista, Pdf, "application/pdf");
        assinado.RegistrarVerificado(Pdf.Length, Convert.ToHexStringLower(SHA256.HashData(Pdf)), DateTimeOffset.UtcNow,
            assinado.ChaveDefinitivaPrevista, true).Should().BeTrue();
        await db.SaveChangesAsync();
        return true;
    });

    private void ConferirLeituras(ConvocadosDaChamadaDeTeste convocados)
    {
        RegistroDecisaoAcesso[] leituras = LeiturasDasInscricoes();
        leituras.Should().HaveCount(convocados.Pessoas.Count);
        leituras.Select(static leitura => leitura.InscricaoId!.Value)
            .Should().BeEquivalentTo(convocados.Pessoas.Select(static pessoa => pessoa.InscricaoId));
        leituras.Should().AllSatisfy(static leitura => (leitura.AtorContaId, leitura.Permissao, leitura.Permitido).Should()
            .Be((ResultadoDaChamadaNoHostDeTeste.PublicaNoCga, Sensiveis, true)));
    }
}
