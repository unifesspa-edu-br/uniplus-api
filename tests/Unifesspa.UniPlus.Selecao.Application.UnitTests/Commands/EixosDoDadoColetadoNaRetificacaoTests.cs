namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.DadoCitadoDeTeste;

/// <summary>
/// A retificação confere os eixos do dado já coletado contra o que as versões publicadas congelaram
/// (UNI-REQ-0144): o domínio e o tipo de campo não mudam sob o dado citado, e o dado novo é copiado do
/// catálogo vivo.
/// </summary>
public sealed class EixosDoDadoColetadoNaRetificacaoTests
{
    [Fact(DisplayName = "Retificar recusa o dado citado por condição de documento cujo domínio o catálogo trocou desde a versão publicada")]
    public async Task Retificar_DominioDoDadoCitadoTrocado_Recusa()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado(new SituacaoDoDadoCitado { DominioCongelado = TipoDoDado.Opcao });

        (Result resposta, IEnumerable<object> eventos) = await cenario.RetificarAsync();

        resposta.Error!.Code.Should().Be(CodigoDaRecusaDoEixoAlterado);
        resposta.Error.Message.Should().Contain(Dado).And.Contain("domínio");
        eventos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Retificar recusa junto o dado que o catálogo reclassificou e o dado citado cujo domínio foi trocado, nessa ordem")]
    public async Task Retificar_DadoReclassificadoEDadoComDominioTrocado_RecusaOsDoisNaOrdem()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado(
            new SituacaoDoDadoCitado { DominioCongelado = TipoDoDado.Opcao, ComItemNovo = true, ItemNovoReclassificadoNoCatalogo = true });

        (Result resposta, IEnumerable<object> eventos) = await cenario.RetificarAsync();

        resposta.Errors.Select(static e => e.Error.Code).Should().Equal("ProcessoSeletivo.DadoColetadoNaoMaisDeclarado", CodigoDaRecusaDoEixoAlterado);
        resposta.Errors[0].Error.Message.Should().Contain(DadoNovo);
        resposta.Errors[1].Error.Message.Should().Contain(Dado).And.Contain("domínio");
        eventos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Retificar recusa o dado citado que o catálogo não tem e, junto, o dado citado cujo domínio foi trocado, nessa ordem")]
    public async Task Retificar_DadoCitadoAusenteEDadoComDominioTrocado_RecusaOsDoisNaOrdem()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado(
            new SituacaoDoDadoCitado { DominioCongelado = TipoDoDado.Opcao, ExigenciaCitaDadoAusenteDoCatalogo = true });

        (Result resposta, IEnumerable<object> eventos) = await cenario.RetificarAsync();

        string[] codigos = [.. resposta.Errors.Select(static e => e.Error.Code)];
        codigos.Should().ContainInOrder("ProcessoSeletivo.DadoCongeladoNaoEncontrado", CodigoDaRecusaDoEixoAlterado);
        resposta.Errors.First(static e => e.Error.Code == "ProcessoSeletivo.DadoCongeladoNaoEncontrado").Error.Message.Should().Contain(DadoAusenteDoCatalogo);
        eventos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Retificar com o dado citado que o catálogo deixou de aceitar e de domínio trocado recusa só a coletabilidade")]
    public async Task Retificar_DadoNaoColetavelComDominioTrocado_RecusaSoAColetabilidade()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado(
            new SituacaoDoDadoCitado { DominioCongelado = TipoDoDado.Opcao, DadoCitadoReclassificadoNoCatalogo = true });

        (Result resposta, IEnumerable<object> eventos) = await cenario.RetificarAsync();

        resposta.Errors.Select(static e => e.Error.Code).Should().Equal("ProcessoSeletivo.DadoColetadoNaoMaisDeclarado");
        eventos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Retificar sem versão reidratável recusa em vez de pular a versão")]
    public async Task Retificar_VersaoNaoReidratavel_Recusa()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado(new SituacaoDoDadoCitado { Reidratavel = false });

        (Result resposta, IEnumerable<object> _) = await cenario.RetificarAsync();

        resposta.Error!.Code.Should().Be("EnvelopeCodec.VersaoDesconhecida");
    }

    [Fact(DisplayName = "Retificação só de datas passa com o catálogo editado num eixo de item coletado que o item não regravou")]
    public async Task Retificar_CatalogoEditadoNoEixoDoItemSemRegravar_Passa()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado(new SituacaoDoDadoCitado { ClassificacaoNoCatalogo = "SENSIVEL" });

        (Result resposta, IEnumerable<object> _) = await cenario.RetificarAsync();

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
    }

    [Fact(DisplayName = "Retificar recopia do catálogo o dado novo e deixa o já coletado com a cópia que a versão publicada congelou")]
    public async Task Retificar_DadosReclassificadosNoCatalogo_RecopiaSoODadoNovo()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado(ReclassificadoNoCatalogoComDadoNovo());

        (Result resposta, IEnumerable<object> _) = await cenario.RetificarAsync();

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        cenario.ClassificacaoDoItem(DadoNovo).Should().Be("IDENTIFICADOR");
        cenario.ClassificacaoDoItem(Dado).Should().Be("PESSOAL", "a versão publicada já coletou o dado com essa cópia");
    }

    [Fact(DisplayName = "Retificar recusa o dado já coletado cujo campo ficou incoerente com o catálogo, orientando desfazer a correção")]
    public async Task Retificar_DadoJaColetadoIncoerenteComOCatalogo_Recusa()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado(new SituacaoDoDadoCitado { DominioNoCatalogo = TipoDoDado.Opcao });

        (Result resposta, IEnumerable<object> eventos) = await cenario.RetificarAsync();

        ConferirRecusaPorCampoIncoerenteComOCatalogo(resposta, eventos);
    }

    private static SituacaoDoDadoCitado ReclassificadoNoCatalogoComDadoNovo() =>
        new() { ClassificacaoNoCatalogo = "IDENTIFICADOR", ComItemNovo = true };

    private static void ConferirRecusaPorCampoIncoerenteComOCatalogo(Result resposta, IEnumerable<object> eventos)
    {
        resposta.IsFailure.Should().BeTrue();
        resposta.Errors.Should().ContainSingle().Which.Field.Should().MatchRegex(@"^/formularios/\d+/itens/\d+/tipoDeCampo$");
        resposta.Error!.Message.Should().Contain("desfaça a correção no catálogo");
        eventos.Should().BeEmpty();
    }
}
