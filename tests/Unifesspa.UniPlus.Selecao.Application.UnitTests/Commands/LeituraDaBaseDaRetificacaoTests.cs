namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

/// <summary>
/// A versão que a retificação sucede: a ausência dela, o motivo normalizado uma vez só e a versão reidratada uma vez só.
/// </summary>
public sealed class LeituraDaBaseDaRetificacaoTests
{
    [Fact(DisplayName = "Sem versão corrente, retificar é transição inválida e a versão nem é reidratada")]
    public async Task SemVersaoCorrente_RecusaSemReidratar()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo);

        Result<BaseDaRetificacao> resposta = await servicos.LeituraDaBase().DaVersaoPublicadaAsync(processo, "Correção do prazo", PrecondicaoIfMatch.Curinga, CancellationToken.None);

        resposta.Error!.Code.Should().Be("ProcessoSeletivo.TransicaoInvalida");
        resposta.Error.Message.Should().Contain("situação atual: Rascunho");
        servicos.Codecs.DidNotReceiveWithAnyArgs().Reidratar(default!);
    }

    [Fact(DisplayName = "O motivo do pedido chega aparado e normalizado, e a base guarda a versão vigente")]
    public async Task MotivoDoPedido_ChegaAparadoENormalizado()
    {
        DependenciasDosHandlersQueCongelam publicado = DependenciasDosHandlersQueCongelam.ParaProcessoPublicado();
        VersaoConfiguracao vigente = (await publicado.Repositorio.ObterVersaoAtualAsync(publicado.Processo.Id, CancellationToken.None))!;

        Result<BaseDaRetificacao> resposta = await publicado.Servicos.LeituraDaBase()
            .DaVersaoPublicadaAsync(publicado.Processo, "  Correção do prazo  ", PrecondicaoIfMatch.Curinga, CancellationToken.None);

        resposta.Value!.Motivo.Should().Be("Correção do prazo");
        resposta.Value.VersaoVigente.Should().BeSameAs(vigente);
    }

    [Fact(DisplayName = "O motivo ausente chega à base como texto vazio, e quem recusa é a conferência do estado")]
    public async Task MotivoAusente_ChegaVazioABase()
    {
        DependenciasDosHandlersQueCongelam publicado = DependenciasDosHandlersQueCongelam.ParaProcessoPublicado();

        Result<BaseDaRetificacao> resposta = await publicado.Servicos.LeituraDaBase()
            .DaVersaoPublicadaAsync(publicado.Processo, null, PrecondicaoIfMatch.Curinga, CancellationToken.None);

        resposta.Value!.Motivo.Should().BeEmpty();
        new RetificacaoPeloDocumento(resposta.Value, ConfiguracaoDeTeste.SemAlteracoes).ConferirEstado(publicado.Processo).Errors
            .Should().ContainSingle().Which.Field.Should().Be("motivo");
    }

    [Fact(DisplayName = "A versão vigente é reidratada uma só vez no fluxo inteiro da retificação")]
    public async Task Retificacao_ReidrataAVersaoVigenteUmaSoVez()
    {
        DependenciasDosHandlersQueCongelam publicado = DependenciasDosHandlersQueCongelam.ParaProcessoPublicado();
        VersaoConfiguracao vigente = (await publicado.Repositorio.ObterVersaoAtualAsync(publicado.Processo.Id, CancellationToken.None))!;

        (Result resposta, _) = await publicado.RetificarAsync();

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        publicado.Codecs.Received(1).Reidratar(vigente);
    }
}
