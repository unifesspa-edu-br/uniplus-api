namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.DadoCitadoDeTeste;

public sealed class EixosDoItemNaRetificacaoTests
{
    [Fact(DisplayName = "Retificar mantém o item cujos eixos são iguais aos do envelope publicado")]
    public async Task Retificar_ItemComOsMesmosEixosDoEnvelopePublicado_Aceita()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        VersaoConfiguracao vigente = (await cenario.Servicos.Repositorio.ObterVersaoAtualAsync(cenario.Processo.Id, CancellationToken.None))!;
        EnvelopeReidratado publicado = cenario.Servicos.Codecs.Reidratar(vigente).Value!;
        EixosDoItemCongelado eixos = EixosDoItemCongelado.De(publicado.Configuracao.Coleta.Itens.Single(static f => f.DadoCodigo == Dado));

        (Result resposta, _) = await cenario.RetificarAsync();

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        resposta.Errors.Should().BeEmpty();
        EixosDoItemCongelado.De(cenario.EntradaCanonicalizada!.Processo.DadosColetados.Single(static f => f.DadoCodigo == Dado))
            .Should().Be(eixos);
    }

    [Fact(DisplayName = "Retificar recusa o item cujo tipo difere do envelope publicado antes de montar ou gravar")]
    public async Task Retificar_TipoDoItemDiferenteDoPublicado_RecusaAntesDeMontar()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado(new SituacaoDoDadoCitado { ItemPublicadoComoData = true });

        (Result resposta, IEnumerable<object> eventos) = await cenario.RetificarAsync();

        FieldError causa = resposta.Errors.Should().ContainSingle().Subject;
        causa.Error.Code.Should().Be(CodigoDaRecusaDoEixoAlterado);
        causa.Error.Message.Should().Contain(Dado).And.Contain("tipo de campo");
        causa.Field.Should().Be($"/formularios/0/itens/{FormularioDeTeste.IndiceDoItemDaInscricao(cenario.Processo, Dado)}");
        await ConferirAusenciaDeEfeitosAsync(cenario, eventos);
    }

    [Fact(DisplayName = "Retificar acumula a troca do item e do metadado do mesmo dado, nessa ordem")]
    public async Task Retificar_ItemEMetadadoDivergentes_RecusaOsDoisNaOrdem()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado(
            new SituacaoDoDadoCitado { ItemPublicadoComoData = true, DominioCongelado = TipoDoDado.Opcao });

        (Result resposta, IEnumerable<object> eventos) = await cenario.RetificarAsync();

        resposta.Errors.Select(static e => e.Error.Code).Should().Equal(CodigoDaRecusaDoEixoAlterado, CodigoDaRecusaDoEixoAlterado);
        resposta.Errors.Select(static e => e.Field).Should().Equal($"/formularios/0/itens/{FormularioDeTeste.IndiceDoItemDaInscricao(cenario.Processo, Dado)}", null);
        resposta.Errors[0].Error.Message.Should().Contain("tipo de campo");
        resposta.Errors[1].Error.Message.Should().Contain("domínio");
        await ConferirAusenciaDeEfeitosAsync(cenario, eventos);
    }

    [Fact(DisplayName = "Retificar recusa o não coletável e continua comparando o eixo do outro item")]
    public async Task Retificar_NaoColetavelEOutroItemTrocado_AcumulaAsRecusas()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado(
            new SituacaoDoDadoCitado { ItemPublicadoComoData = true, ComItemNovo = true, ItemNovoReclassificadoNoCatalogo = true });

        (Result resposta, IEnumerable<object> eventos) = await cenario.RetificarAsync();

        resposta.Errors.Select(static e => e.Error.Code).Should().Equal("ProcessoSeletivo.DadoColetadoNaoMaisDeclarado", CodigoDaRecusaDoEixoAlterado);
        resposta.Errors[0].Error.Message.Should().Contain(DadoNovo);
        resposta.Errors[1].Error.Message.Should().Contain(Dado).And.Contain("tipo de campo");
        await ConferirAusenciaDeEfeitosAsync(cenario, eventos);
    }

    [Fact(DisplayName = "Retificar o item não coletável e divergente recusa só a coletabilidade")]
    public async Task Retificar_MesmoItemNaoColetavelETrocado_RecusaSoAColetabilidade()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado(
            new SituacaoDoDadoCitado { ItemPublicadoComoData = true, DadoCitadoReclassificadoNoCatalogo = true });

        (Result resposta, IEnumerable<object> eventos) = await cenario.RetificarAsync();

        resposta.Errors.Should().ContainSingle().Which.Error.Code.Should().Be("ProcessoSeletivo.DadoColetadoNaoMaisDeclarado");
        await ConferirAusenciaDeEfeitosAsync(cenario, eventos);
    }

    private static async Task ConferirAusenciaDeEfeitosAsync(CenarioDeRetificacaoPublicada cenario, IEnumerable<object> eventos)
    {
        eventos.Should().BeEmpty();
        cenario.Processo.DomainEvents.Should().BeEmpty();
        cenario.EntradaCanonicalizada.Should().BeNull();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }
}
