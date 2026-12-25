namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Se a fase publicada pede documento que depende do vínculo ativo de graduação.</summary>
public sealed class FaseNaVersaoVigenteDoVinculoTests
{
    private static readonly DateTimeOffset Instante = new(2027, 1, 29, 12, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "A fase com documento que depende do vínculo diz que depende")]
    public async Task Ler_ComDocumento_Depende() =>
        (await DependeAsync(CenarioDaVerificacaoDoVinculo.VersaoComDocumentoQueDependeDoVinculo())).Should().BeTrue();

    [Fact(DisplayName = "A fase sem documento que dependa do vínculo diz que não depende")]
    public async Task Ler_SemDocumento_NaoDepende() =>
        (await DependeAsync(CenarioDoRascunhoDaConvocacao.EnvelopeDoFormulario())).Should().BeFalse();

    [Fact(DisplayName = "O documento de um formulário facultativo não faz a fase depender do vínculo")]
    public async Task Ler_FormularioFacultativo_NaoDepende() =>
        (await DependeAsync(CenarioDaVerificacaoDoVinculo.VersaoComDocumentoQueDependeDoVinculo(formularioObrigatorio: false)))
            .Should().BeFalse();

    [Fact(DisplayName = "O documento de outra fase não faz a fase depender do vínculo")]
    public async Task Ler_DocumentoDeOutraFase_NaoDepende()
    {
        FaseCronograma outra = ApoioDosDocumentosExigidos.FaseQualquer();
        EnvelopeReidratado lida = ComMaisUmaFase(CenarioDaVerificacaoDoVinculo.VersaoComDocumentoQueDependeDoVinculo(), outra);

        (await DependeAsync(lida)).Should().BeTrue();
        (await DependeAsync(lida, outra.Id)).Should().BeFalse();
    }

    private static EnvelopeReidratado ComMaisUmaFase(EnvelopeReidratado lida, FaseCronograma fase)
    {
        ConfiguracaoPublicada conforme = lida.Configuracao;
        return new EnvelopeReidratado(
            new ConfiguracaoPublicada(
                new CronogramaDeclarado(conforme.Cronograma.Localidade, null, [.. conforme.Cronograma.CronogramaFases, fase]),
                conforme.Avaliacao, conforme.Vagas, conforme.Exigencias, conforme.Coleta, conforme.DivulgacaoETaxa, null),
            lida.Dados, lida.HashDocumento, lida.FusoHorario, retificacao: null, conformidade: null, lida.DadosDeCatalogo);
    }

    private static Guid DoFormulario(EnvelopeReidratado lida) => lida.Configuracao.Coleta.Formularios[0].FaseId!.Value;

    private static async Task<bool> DependeAsync(EnvelopeReidratado lida, Guid? fase = null)
    {
        Guid processo = Guid.CreateVersion7();
        VersaoConfiguracao versao = ApoioDaListaDeInscricoes.NovaVersao(processo);
        IProcessoSeletivoRepository processos = Substitute.For<IProcessoSeletivoRepository>();
        processos.ObterVersaoVigenteAsync(processo, Instante, Arg.Any<CancellationToken>()).Returns(versao);
        ConfiguracaoVigenteDoProcesso vigente = new(processos, ApoioDaListaDeInscricoes.RegistroDas((versao, lida)));

        return (await new FaseNaVersaoVigenteDoProcesso(vigente, processos)
            .LerAsync(processo, fase ?? DoFormulario(lida), Instante, CancellationToken.None))
            .Value!.AlgumDocumentoDependeDoVinculo;
    }
}
