namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>O que o resumo do formulário da convocação diz do que já se enviou dele.</summary>
public sealed class ResumoDosEnviosNaConvocacaoTests
{
    [Fact(DisplayName = "O formulário nunca enviado não tem comprovante nem alteração por enviar")]
    public async Task Resumo_SemEnvio()
    {
        CenarioDoEnvioNaConvocacao cenario = new();
        cenario.ArquivoVerificado(cenario.Laudo);

        FormularioDaConvocacaoResumoDto resumo = await cenario.ResumoNaListaAsync();

        resumo.NumeroDoUltimoComprovante.Should().BeNull();
        resumo.AlteracaoNaoEnviada.Should().BeFalse();
    }

    [Fact(DisplayName = "O número do último comprovante é o desta convocação, e não o de outra")]
    public async Task Resumo_NumeroDoComprovanteDestaConvocacao()
    {
        CenarioDoEnvioNaConvocacao cenario = new();
        cenario.EnviarNestaConvocacao();
        cenario.Convocacao.Emitidos =
        [
            new(Guid.CreateVersion7(), CenarioDoRascunhoDaConvocacao.Formulario, 5),
            new(cenario.Convocacao.ConvocacaoId, CenarioDoRascunhoDaConvocacao.Formulario, 2),
        ];

        FormularioDaConvocacaoResumoDto resumo = await cenario.ResumoNaListaAsync();

        resumo.NumeroDoUltimoComprovante.Should().Be(2);
        resumo.AlteracaoNaoEnviada.Should().BeFalse();
    }

    [Fact(DisplayName = "O arquivo acrescentado depois do envio é alteração por enviar")]
    public async Task Resumo_ArquivoAcrescentado()
    {
        CenarioDoEnvioNaConvocacao cenario = new();
        cenario.EnviarNestaConvocacao();
        cenario.ArquivoAcrescentado(cenario.Laudo);

        (await cenario.ResumoNaListaAsync()).AlteracaoNaoEnviada.Should().BeTrue();
    }

    [Fact(DisplayName = "O arquivo retirado depois do envio é alteração por enviar")]
    public async Task Resumo_ArquivoRetirado()
    {
        CenarioDoEnvioNaConvocacao cenario = new();
        ArquivoDaApresentacao enviado = cenario.ArquivoVerificado(cenario.Laudo);
        cenario.EnviarNestaConvocacao();
        cenario.RetiradaGuardada(enviado);

        (await cenario.ResumoNaListaAsync()).AlteracaoNaoEnviada.Should().BeTrue();
    }
}
