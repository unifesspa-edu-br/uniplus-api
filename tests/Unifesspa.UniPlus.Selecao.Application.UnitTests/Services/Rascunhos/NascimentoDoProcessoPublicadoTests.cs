namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Rascunhos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>
/// O que o nascimento acrescenta ao contexto depois da conferência: o processo, cada motivo do documento já ligado ao processo e a
/// remoção do rascunho. Nada é salvo aqui.
/// </summary>
public sealed class NascimentoDoProcessoPublicadoTests
{
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IMotivoDeDecisaoDoProcessoRepository _motivos = Substitute.For<IMotivoDeDecisaoDoProcessoRepository>();
    private readonly IRascunhoDeProcessoSeletivoRepository _rascunhos = Substitute.For<IRascunhoDeProcessoSeletivoRepository>();

    private NascimentoDoProcessoPublicado Servico => new(_processos, _motivos, _rascunhos);

    private static (ConfiguracaoDoRascunho Nascido, RascunhoDeProcessoSeletivo Rascunho) NascidoComUmMotivo()
    {
        ProcessoSeletivo emMemoria = ProcessoSeletivoConformeBuilder.Criar("Processo do rascunho");
        MotivoDeDecisao cadastro = MotivoDeTeste.Motivo();
        MotivoDeDecisaoDoProcesso escolha = MotivoDeTeste.Escolhido(emMemoria, MotivoDeTeste.LugarDaPrimeiraFase(emMemoria), cadastro);
        ConfiguracaoLida lida = new(emMemoria.Declaracao(), [new MotivoEscolhidoComOrigem(escolha, cadastro)], new ProvaPresencialLida(null, OrigemNoDocumento.Identidade, 100));
        RascunhoDeProcessoSeletivo rascunho = new CenarioDoRascunho().ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps);
        PrimeiraPublicacaoDoRascunho origem = new(new(DateTimeOffset.UnixEpoch, new DateOnly(1970, 1, 1)), lida.Configuracao.Origem, lida.MotivosEscolhidos, lida.Configuracao.Coleta.OpcoesDosDados);

        return (new ConfiguracaoDoRascunho(emMemoria, lida, origem), rascunho);
    }

    [Fact(DisplayName = "Acrescenta o processo ao contexto sem salvar")]
    public async Task AcrescentaOProcesso()
    {
        (ConfiguracaoDoRascunho nascido, RascunhoDeProcessoSeletivo rascunho) = NascidoComUmMotivo();

        await Servico.RegistrarAsync(nascido, rascunho, CancellationToken.None);

        await _processos.Received(1).AdicionarAsync(nascido.Processo, Arg.Any<CancellationToken>());
        _processos.ReceivedCalls().Should().HaveCount(1);
    }

    [Fact(DisplayName = "Acrescenta cada motivo do documento ligado ao processo que nasceu")]
    public async Task AcrescentaOsMotivosLigadosAoProcesso()
    {
        (ConfiguracaoDoRascunho nascido, RascunhoDeProcessoSeletivo rascunho) = NascidoComUmMotivo();

        await Servico.RegistrarAsync(nascido, rascunho, CancellationToken.None);

        MotivoDeDecisaoDoProcesso original = nascido.Lida.MotivosEscolhidos.Single().Escolhido;
        await _motivos.Received(1).AdicionarAsync(
            Arg.Is<MotivoDeDecisaoDoProcesso>(motivo =>
                motivo.ProcessoSeletivoId == nascido.Processo.Id
                && motivo.MotivoDeDecisaoOrigemId == original.MotivoDeDecisaoOrigemId
                && motivo.Lugar == original.Lugar
                && !ReferenceEquals(motivo, original)),
            Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Remove o rascunho na mesma gravação")]
    public async Task RemoveORascunho()
    {
        (ConfiguracaoDoRascunho nascido, RascunhoDeProcessoSeletivo rascunho) = NascidoComUmMotivo();

        await Servico.RegistrarAsync(nascido, rascunho, CancellationToken.None);

        _rascunhos.Received(1).Remover(rascunho);
    }
}
