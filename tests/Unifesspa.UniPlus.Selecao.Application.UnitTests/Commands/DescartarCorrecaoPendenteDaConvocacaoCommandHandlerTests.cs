namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDoRascunhoDaConvocacao;

/// <summary>O descarte do que se mudou nos arquivos de um formulário da convocação e ainda não foi enviado.</summary>
public sealed class DescartarCorrecaoPendenteDaConvocacaoCommandHandlerTests
{
    private readonly CenarioDoEnvioNaConvocacao _cenario = new();

    [Theory(DisplayName = "A correção do formulário é descartada dentro do prazo de envio e depois dele")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Descartar_DentroEForaDoPrazo_Remove(bool dentroDoPrazo)
    {
        _cenario.EnviarNestaConvocacao();
        _cenario.ArquivoAcrescentado(_cenario.Laudo);
        _cenario.Convocacao.Agora = dentroDoPrazo ? Inicio.AddDays(2) : Fim.AddDays(1);

        (await _cenario.DescartarCorrecaoAsync()).IsSuccess.Should().BeTrue();

        await _cenario.Correcoes.Received(1).RemoverAsync(_cenario.Guardada!, Arg.Any<CancellationToken>());
        await _cenario.Convocacao.UnidadeDeTrabalho.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Sem correção do formulário, o descarte é recusado sem avançar a revisão")]
    public async Task Descartar_SemCorrecao_Recusa()
    {
        _cenario.EnviarNestaConvocacao();

        Result descartada = await _cenario.DescartarCorrecaoAsync();

        descartada.Error!.Code.Should().Be(InscricaoErrorCodes.CorrecaoPendenteNaoEncontrada);
        await _cenario.Convocacao.Inscricoes.DidNotReceiveWithAnyArgs().TentarAvancarRevisaoAsync(default, default, default, default);
    }

    [Fact(DisplayName = "A correção de outro formulário da mesma convocação continua guardada")]
    public async Task Descartar_OutroFormulario_Continua()
    {
        _cenario.EnviarNestaConvocacao();
        _cenario.ArquivoAcrescentado(_cenario.Laudo);
        CorrecaoPendente deOutro = ComOutroFormulario();

        (await _cenario.DescartarCorrecaoAsync()).IsSuccess.Should().BeTrue();

        await _cenario.Correcoes.Received(1).RemoverAsync(_cenario.Guardada!, Arg.Any<CancellationToken>());
        await _cenario.Correcoes.DidNotReceive().RemoverAsync(deOutro, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Se a inscrição mudou entre a leitura e o descarte, nada é apagado")]
    public async Task Descartar_RevisaoAlterada_NaoRemove()
    {
        _cenario.EnviarNestaConvocacao();
        _cenario.ArquivoAcrescentado(_cenario.Laudo);
        _cenario.Convocacao.RevisaoAvanca = false;

        Result descartada = await _cenario.DescartarCorrecaoAsync();

        descartada.Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.InscricaoAlterada);
        await _cenario.Correcoes.DidNotReceiveWithAnyArgs().RemoverAsync(default!, default);
        await _cenario.Convocacao.UnidadeDeTrabalho.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    private CorrecaoPendente ComOutroFormulario()
    {
        Guid inscricao = _cenario.Convocacao.InscricaoId;
        Guid preenchimento = Guid.CreateVersion7();
        CorrecaoPendente deOutro = CorrecaoPendente.Criar(
            inscricao, preenchimento, FormularioDaInscricao.Inicial(Guid.CreateVersion7(), PersonasDeTeste.FernandaDrumond));
        Dictionary<string, Guid> enviados = new(StringComparer.Ordinal)
        {
            [Formulario] = _cenario.PreenchimentoProprio,
            ["OUTRO_FORMULARIO"] = preenchimento,
        };
        _cenario.Correcoes.ObterDaConvocacaoAsync(inscricao, _cenario.Convocacao.ConvocacaoId, Arg.Any<CancellationToken>())
            .Returns(_ => new CorrecoesDaInscricao(inscricao, enviados, [_cenario.Guardada!, deOutro]));
        return deOutro;
    }
}
