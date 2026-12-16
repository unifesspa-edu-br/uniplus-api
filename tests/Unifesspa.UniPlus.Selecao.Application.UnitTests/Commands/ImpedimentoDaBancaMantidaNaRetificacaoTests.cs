namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaRetificacaoDeBancaMantida;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaRetificacaoDeProduto;

public sealed class ImpedimentoDaBancaMantidaNaRetificacaoTests
{
    private const string Campo = "impedeQuemAvaliouDeJulgarORecurso";

    [Theory]
    [InlineData(false, null, true)]
    [InlineData(true, null, true)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    [InlineData(false, true, null)]
    [InlineData(true, true, null)]
    public async Task Retificar_ImpedimentoEmFaseNaoIniciada_AplicaEGrava(bool naEtapa, bool? anterior, bool? novo)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        DeclararImpedimento(cenario, naEtapa, anterior);
        JsonObject documentoBase = Documento(cenario, incluirChaveDaFase: true);
        if (anterior.HasValue) Banca(documentoBase, naEtapa)[Campo] = anterior.Value;
        JsonObject enviado = documentoBase.DeepClone().AsObject();
        if (novo.HasValue) Banca(enviado, naEtapa)[Campo] = novo.Value; else Banca(enviado, naEtapa).Remove(Campo);
        (Result resposta, _) = await RetificarAsync(cenario, enviado, documentoBase);
        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(erro => erro.Error.Message)));
        Impedimento(cenario.EntradaCanonicalizada!.Processo, naEtapa, ChaveDaBanca(cenario, naEtapa)).Should().Be(novo);
        await cenario.Servicos.Repositorio.Received(1).AdicionarVersaoConfiguracaoAsync(Arg.Any<VersaoConfiguracao>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Retificar_ImpedimentoEmFaseIniciadaOuConcluida_RecusaSemGravar(bool naEtapa, bool concluida)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        if (concluida) ConcluirFase(cenario); else IniciarFase(cenario);
        JsonObject documentoBase = Documento(cenario, incluirChaveDaFase: true);
        JsonObject enviado = documentoBase.DeepClone().AsObject();
        Banca(enviado, naEtapa)[Campo] = true;
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, enviado, documentoBase);
        resposta.Errors.Should().Contain(erro => erro.Error.Code == (concluida ? RetificacaoErrorCodes.FaseConcluidaAlterada : RetificacaoErrorCodes.FaseEmAndamentoAlterada));
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_ImpedimentoEModalidadesEmFaseIniciada_MantemOrdemDasRecusas(bool naEtapa)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes(duasModalidades: true);
        CadastrosDasVagasDoRascunhoDeTeste.CadastrarModalidades(cenario.Servicos.CadastrosDaRetificacao, [CadastrosVivos.Modalidade("AC"), CadastrosVivos.Modalidade("LB_PPI")]);
        cenario.Servicos.ComModalidades(cenario.Servicos.CadastrosDaRetificacao.Modalidades);
        IniciarFase(cenario);
        JsonObject documentoBase = Documento(cenario, incluirChaveDaFase: true);
        Banca(documentoBase, naEtapa)["modalidadesDaConvocacao"] = new JsonArray("AC", "LB_PPI");
        JsonObject enviado = documentoBase.DeepClone().AsObject();
        Banca(enviado, naEtapa)[Campo] = true;
        Banca(enviado, naEtapa)["modalidadesDaConvocacao"] = new JsonArray("LB_PPI", "AC");
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, enviado, documentoBase);
        resposta.Errors.Select(erro => erro.Error.Code).Should().Equal(RetificacaoErrorCodes.FaseEmAndamentoAlterada, RetificacaoErrorCodes.FaseEmAndamentoAlterada);
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_BancaNovaComImpedimento_AceitaEGrava(bool naEtapa)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        JsonObject documentoBase = Documento(cenario, incluirChaveDaFase: true);
        JsonObject enviado = documentoBase.DeepClone().AsObject();
        JsonObject nova = Banca(enviado, naEtapa).DeepClone().AsObject();
        nova["chave"] = "nova";
        nova[Campo] = true;
        Banca(enviado, naEtapa).Parent!.AsArray().Add(nova);
        (Result resposta, _) = await RetificarAsync(cenario, enviado, documentoBase);
        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(erro => erro.Error.Message)));
        Impedimento(cenario.EntradaCanonicalizada!.Processo, naEtapa, "nova").Should().BeTrue();
        await cenario.Servicos.Repositorio.Received(1).AdicionarVersaoConfiguracaoAsync(Arg.Any<VersaoConfiguracao>(), Arg.Any<CancellationToken>());
    }

    private static void DeclararImpedimento(CenarioDeRetificacaoPublicada cenario, bool naEtapa, bool? valor)
    {
        if (naEtapa) cenario.Processo.Etapas.Single().Bancas.Single().DeclararImpedimentoDeQuemAvaliou(valor);
        else cenario.Processo.CronogramaFases.Single().BancasRequeridas.Single(banca => banca.Chave.Valor == ChaveDaBanca(cenario, false)).DeclararImpedimentoDeQuemAvaliou(valor);
    }

    private static bool? Impedimento(ProcessoSeletivo processo, bool naEtapa, string chave) => naEtapa
        ? processo.Etapas.Single().Bancas.Single(banca => banca.Chave.Valor == chave).ImpedeQuemAvaliouDeJulgarORecurso
        : processo.CronogramaFases.Single().BancasRequeridas.Single(banca => banca.Chave.Valor == chave).ImpedeQuemAvaliouDeJulgarORecurso;
}
