namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Chamadas;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDaPublicacaoDeChamada;

/// <summary>A chamada e o seu ato de convocação são gravados juntos, ou nenhum dos dois é.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class AtoDaChamadaEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "POST publica o ato ligado à chamada, em nome da unidade da fase, e o PDF chega à página pública")]
    public async Task Post_Publicada_RegistraODocumentoEOAto()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "ato da chamada");

        Guid chamada = await cenario.PublicarConsultadaAsync();

        AtoDoProcesso ato = (await cenario.Convocacao.PublicadasAsync()).Should().ContainSingle().Subject;
        ato.PublicacaoComContexto!.Contexto.Should().Be(new ContextoDaPublicacao(chamada, await cenario.VersaoVigenteAsync()));
        ato.OcorrenciaDaPublicacao!.ItemDoEdital.Should().EndWith($"|{ConvocacaoDoCenario.TipoDoAto}|-");
        ato.DocumentoPrincipalId.Should().Be(cenario.Convocacao.DocumentoId);
        (await AtoNoRegistroCentral.LerAsync(fixture.Factory, ato.Id)).Orgao.Should().Be(UnidadesDeTeste.Ceps.Sigla);
        using HttpClient publico = fixture.Factory.CreateClient();
        JsonElement divulgado = await PublicarAtoAvulsoEndpointTests.AguardarNaPaginaPublicaAsync(publico, cenario.Publicado.ProcessoId, ato.Id);
        divulgado.GetProperty("documentos").GetArrayLength().Should().Be(1);
    }

    [Fact(DisplayName = "POST com o ato incompleto é 422 com todas as causas dele, cada uma no seu campo, e não grava nada")]
    public async Task Post_AtoIncompleto_422()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "ato incompleto");
        object ato = new { numero = new string('9', 61), anexos = new object?[] { null } };

        using HttpResponseMessage resposta = await cenario.PublicarAsync(cenario.Pedido(1, await cenario.ResumoAsync(), ato));

        (await RecusaLida.DeAsync(resposta)).Causas.Select(causa => (causa.Campo, causa.Codigo)).Should().Equal(
            ("ato.numero", "uniplus.validacao.tamanho"),
            ("ato.dataDoAto", "uniplus.validacao.obrigatorio"),
            ("ato.assinante", "uniplus.validacao.obrigatorio"),
            ("ato.documentoPrincipalId", "uniplus.validacao.obrigatorio"),
            ("ato.anexos[0].documentoId", "uniplus.validacao.obrigatorio"));
        await NadaFicouAsync(cenario);
    }

    [Fact(DisplayName = "POST com documento que não é do processo é 422 no campo do ato e não grava nada")]
    public async Task Post_DocumentoDesconhecido_422()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "documento desconhecido");

        using HttpResponseMessage resposta = await cenario.PublicarAsync(
            cenario.Pedido(1, await cenario.ResumoAsync(), ConvocacaoDoCenario.Ato(Guid.CreateVersion7())));

        CausaLida causa = (await RecusaLida.DeAsync(resposta)).Causas.Should().ContainSingle().Subject;
        causa.Campo.Should().Be("ato.documentoPrincipalId");
        causa.Codigo.Should().Be("uniplus.selecao.ato_do_processo.documento_nao_encontrado");
        await NadaFicouAsync(cenario);
    }

    [Fact(DisplayName = "POST com arquivo da unidade dona, de quem só publica na unidade da fase, tem a mesma recusa do documento que não existe")]
    public async Task Post_DocumentoDaUnidadeDona_RecusaComoInexistente()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "documento da unidade dona");
        Guid daDona = await PublicarAtoAvulsoEndpointTests.SemearDocumentoAsync(
            fixture.Factory, cenario.Publicado.ProcessoId, TiposDeMidiaDeArquivo.Pdf, "convocacao.pdf");
        string resumo = await cenario.ResumoAsync();

        using HttpResponseMessage recusada = await cenario.PublicarAsync(cenario.Pedido(1, resumo, ConvocacaoDoCenario.Ato(daDona)));
        using HttpResponseMessage inexistente = await cenario.PublicarAsync(cenario.Pedido(1, resumo, ConvocacaoDoCenario.Ato(Guid.CreateVersion7())));

        CausaLida causa = (await RecusaLida.DeAsync(recusada)).Causas.Should().ContainSingle().Subject;
        causa.Campo.Should().Be("ato.documentoPrincipalId");
        (await RecusaLida.DeAsync(inexistente)).Causas.Should().Equal(causa);
        await NadaFicouAsync(cenario);
    }

    [Fact(DisplayName = "A falha depois de escrever a chamada e o ato desfaz os dois, e a nova tentativa publica com o mesmo documento")]
    public async Task Post_FalhaNaGravacao_NaoFicaChamadaNemAto()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "falha na gravação");
        object pedido = cenario.Pedido(1, await cenario.ResumoAsync());
        cenario.Falha.Armar();

        using HttpResponseMessage falhou = await cenario.PublicarAsync(pedido);

        falhou.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        await NadaFicouAsync(cenario);
        await cenario.PublicarConsultadaAsync();
        (await cenario.Convocacao.ContarAsync()).Should().Be((1, 1, 1));
    }

    [Fact(DisplayName = "O ato recusado pelo registro central não deixa a chamada gravada")]
    public async Task Post_RegistroCentralRecusa_NaoFicaChamadaNemAto()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "registro central recusa");
        IRegistroDeAtoNormativo registro = Substitute.For<IRegistroDeAtoNormativo>();
        registro.RegistrarAsync(Arg.Any<AtoNormativoPublicado>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure(new DomainError(AtoDoProcessoErrorCodes.DocumentoJaUsadoEmOutroAto, "Recusa do registro central.")));

        using HttpResponseMessage resposta = await cenario.PublicarComServicoTrocadoAsync(
            cenario.Pedido(1, await cenario.ResumoAsync()), ServiceDescriptor.Singleton(registro));

        (await RecusaLida.DeAsync(resposta)).Codigos.Should().Equal("uniplus.selecao.ato_do_processo.documento_ja_usado_em_outro_ato");
        await registro.Received(1).RegistrarAsync(Arg.Any<AtoNormativoPublicado>(), Arg.Any<CancellationToken>());
        await NadaFicouAsync(cenario);
    }

    [Fact(DisplayName = "Fuso institucional não reconhecido é falha do servidor: 500 sozinho, mesmo com o período de envio invertido")]
    public async Task Post_FusoNaoReconhecido_500SemAsRecusas()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "fuso não reconhecido");
        object pedido = new
        {
            numero = 1,
            inicioDoEnvio = Agora.AddDays(25),
            fimDoEnvio = Agora.AddDays(20),
            resumoDaProposta = await cenario.ResumoAsync(),
            ato = ConvocacaoDoCenario.Ato(cenario.Convocacao.DocumentoId),
        };

        using HttpResponseMessage resposta = await cenario.PublicarComServicoTrocadoAsync(
            pedido, ServiceDescriptor.Singleton<IResolvedorFusoInstitucional>(new ResolvedorFusoIndisponivelDeTeste()));

        await ConferirFalhaDoFusoAsync(resposta);
        await NadaFicouAsync(cenario);
    }

    private static async Task ConferirFalhaDoFusoAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.InternalServerError, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        problema.RootElement.GetProperty("code").GetString().Should().Be("uniplus.selecao.processo_seletivo.fuso_institucional_nao_reconhecido");
        problema.RootElement.TryGetProperty("errors", out _).Should().BeFalse(corpo);
    }

    [Fact(DisplayName = "A segunda chamada da fase publica o seu próprio ato, e o da primeira continua registrado")]
    public async Task Registrar_SegundaChamada_TemAtoProprio()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "segunda chamada");
        Guid primeira = await cenario.PublicarConsultadaAsync();
        // A rota ainda não publica a segunda chamada, que depende da lista de espera: o ato entra pela porta do Ingresso.
        Guid segunda = await cenario.SemearChamadaAsync(2, cenario.SegundaInscricaoId);

        await cenario.Convocacao.RegistrarAsync(segunda, await cenario.VersaoVigenteAsync());

        (await cenario.Convocacao.PublicadasAsync()).Select(ato => ato.PublicacaoComContexto!.Contexto!.ChamadaId)
            .Should().BeEquivalentTo([primeira, segunda]);
        (await cenario.Convocacao.ContarAsync()).Should().Be((2, 2, 2));
    }

    [Fact(DisplayName = "A convocação não se publica sozinha pela rota dos itens do edital")]
    public async Task PostDoItem_Convocacao_422()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "convocação sozinha");

        using HttpResponseMessage resposta = await cenario.PublicarOItemDaConvocacaoAsync();

        (await RecusaLida.DeAsync(resposta)).Codigos.Should().Equal("uniplus.selecao.ato_do_processo.publicado_com_a_chamada");
        (await cenario.Convocacao.ContarAsync()).Should().Be((0, 0, 0));
    }

    [Fact(DisplayName = "A errata da convocação sai pela rota do item, corrige o ato da chamada e não publica outra chamada")]
    public async Task PostDoItem_ErrataDaConvocacao_201()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "errata da convocação");
        await cenario.PublicarConsultadaAsync();
        AtoDoProcesso original = (await cenario.Convocacao.PublicadasAsync()).Single();

        using HttpResponseMessage resposta = await cenario.PublicarOItemDaConvocacaoAsync(original.Id);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        (await cenario.Convocacao.PublicadasAsync()).Should().HaveCount(2).And.ContainSingle(ato => ato.AtoCorrigidoId == original.Id);
        (await cenario.ChamadasAsync()).Should().ContainSingle();
    }

    [Fact(DisplayName = "A publicação aceita não grava registro de acesso, e por isso não espera por ele com o processo travado")]
    public async Task Post_Publicada_NaoGravaRegistroDeAcesso()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "publicação sem registro");
        object pedido = cenario.Pedido(1, await cenario.ResumoAsync());
        RegistroDeDecisoesDeTeste registro = cenario.Servicos.GetRequiredService<RegistroDeDecisoesDeTeste>();
        int anteriores = registro.Registrados.Count;

        using HttpResponseMessage resposta = await cenario.PublicarAsync(pedido);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        registro.Registrados.Should().HaveCount(anteriores);
    }

    private static async Task NadaFicouAsync(CenarioDaPublicacaoDeChamada cenario)
    {
        (await cenario.ChamadasAsync()).Should().BeEmpty();
        (await cenario.Convocacao.ContarAsync()).Should().Be((0, 0, 0));
    }
}
