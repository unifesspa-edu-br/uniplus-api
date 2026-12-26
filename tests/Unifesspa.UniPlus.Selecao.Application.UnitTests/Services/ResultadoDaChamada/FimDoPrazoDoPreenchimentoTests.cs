namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using static CenarioDoResultadoDaChamada;

/// <summary>O fim que vale para o envio de uma convocação no momento de encerrá-lo. Pessoas fictícias.</summary>
public sealed class FimDoPrazoDoPreenchimentoTests
{
    private readonly CenarioDoResultadoDaChamada _cenario = new();
    private readonly FaseCronograma _fase = FaseDeHabilitacao();

    [Fact(DisplayName = "Na convocação, vale o fim da chamada, lido depois de prender o processo")]
    public async Task Obter_Convocacao_PrendeOProcessoAntesDeLer()
    {
        ConvocacaoView convocado = Convocar(FimDoEnvio);

        (await ObterAsync(convocado, convocado.Id)).Should().Be(FimDoEnvio);

        Received.InOrder(() =>
        {
            _ = _cenario.Processos.TravarParaLeituraAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
            _ = _cenario.Convocacoes.DaInscricaoAsync(convocado.InscricaoId, Arg.Any<CancellationToken>());
            _ = _cenario.Processos.ObterVersoesAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
        });
    }

    [Theory(DisplayName = "A retificação só adia o fim declarado se vigorar antes de ele passar")]
    [InlineData(-1, 3)]
    [InlineData(1, 0)]
    public async Task Obter_Retificada_SoAdiaAntesDoFim(int diasDoFimAteAVigencia, int diasAdiados)
    {
        ConvocacaoView convocado = Convocar(FimDoEnvio);
        Publicar(FimDoEnvio.AddDays(3), FimDoEnvio.AddDays(diasDoFimAteAVigencia));

        (await ObterAsync(convocado, convocado.Id)).Should().Be(FimDoEnvio.AddDays(diasAdiados));
    }

    [Fact(DisplayName = "A convocação que não existe mais não tem fim de prazo")]
    public async Task Obter_ConvocacaoAusente_SemFim() =>
        (await ObterAsync(Convocar(FimDoEnvio), Guid.CreateVersion7())).Should().BeNull();

    private ConvocacaoView Convocar(DateTimeOffset fim)
    {
        ConvocacaoView convocado = _cenario.Convocar(_cenario.Chamar(Publicar(fim)));
        _cenario.Convocacoes.DaInscricaoAsync(convocado.InscricaoId, Arg.Any<CancellationToken>()).Returns([convocado]);
        return convocado;
    }

    private VersaoConfiguracao Publicar(DateTimeOffset fim, DateTimeOffset? vigencia = null) =>
        _cenario.Publicar(new(_fase) { Formularios = [FormularioComFim(_fase, fim)], VigenteAPartirDe = vigencia });

    private Task<DateTimeOffset?> ObterAsync(ConvocacaoView convocado, Guid convocacaoId) =>
        new FimDoPrazoDoPreenchimento(new(_cenario.Processos, _cenario.Codecs), _cenario.Convocacoes, _cenario.Processos, _cenario.Codecs)
            .ObterAsync(
                new ContextoDoEncerramento(convocado.InscricaoId, _cenario.ProcessoId, "HABILITACAO", 1, null, [], [], []) { ConvocacaoId = convocacaoId },
                CancellationToken.None);
}
