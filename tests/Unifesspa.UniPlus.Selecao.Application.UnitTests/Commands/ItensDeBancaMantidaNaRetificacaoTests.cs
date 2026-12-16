namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaRetificacaoDeBancaMantida;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaRetificacaoDeProduto;

public sealed class ItensDeBancaMantidaNaRetificacaoTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_ItensEmFaseNaoIniciada_AplicaEGrava(bool naEtapa)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        string chave = ChaveDaBanca(cenario, naEtapa);
        IdentidadeDaBanca identidade = cenario.Processo.IdentidadesDasBancas.Single(b => b.Lugar == (naEtapa ? LugarDaBanca.Etapa : LugarDaBanca.Fase) && b.Chave.Valor == chave);
        identidade.ConciliarDeclaracao(identidade.ComoDeclarada() with { Itens = [ItemDeConferencia.Criar(ChaveLocal.Criar("documento").Value, "Texto anterior", 1)] });
        JsonObject baseDoDocumento = Documento(cenario, incluirChaveDaFase: true);
        Banca(baseDoDocumento, naEtapa)["itensDeConferencia"] = JsonNode.Parse("""[{"chave":"documento","texto":"Texto anterior"}]""");
        JsonObject enviado = baseDoDocumento.DeepClone().AsObject();
        Banca(enviado, naEtapa)["itensDeConferencia"]![0]!["texto"] = "Conferir documento";
        (Result resposta, _) = await RetificarAsync(cenario, enviado, baseDoDocumento);
        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(e => e.Error.Message)));
        cenario.EntradaCanonicalizada!.Processo.IdentidadesDasBancas.Single(b => b.Lugar == (naEtapa ? LugarDaBanca.Etapa : LugarDaBanca.Fase) && b.Chave.Valor == chave)
            .ItensDeConferencia.Should().ContainSingle().Which.Texto.Should().Be("Conferir documento");
        await cenario.Servicos.Repositorio.Received(1).AdicionarVersaoConfiguracaoAsync(Arg.Any<VersaoConfiguracao>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Retificar_ItensEmFaseIniciadaOuConcluida_RecusaSemGravar(bool naEtapa, bool concluida)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        if (concluida) ConcluirFase(cenario); else IniciarFase(cenario);
        JsonObject baseDoDocumento = Documento(cenario, incluirChaveDaFase: true);
        JsonObject enviado = baseDoDocumento.DeepClone().AsObject();
        Banca(enviado, naEtapa)["itensDeConferencia"] = JsonNode.Parse("""[{"chave":"documento","texto":"Conferir documento"}]""");
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, enviado, baseDoDocumento);
        resposta.Errors.Should().Contain(e => e.Error.Code == (concluida ? RetificacaoErrorCodes.FaseConcluidaAlterada : RetificacaoErrorCodes.FaseEmAndamentoAlterada));
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Theory]
    [InlineData(false, "/cronograma/fases/0/bancasRequeridas/0")]
    [InlineData(true, "/etapas/0/bancas/0")]
    public async Task Retificar_ChaveRepetidaETextoVazio_RecusaChaveSemGravar(bool naEtapa, string ponteiro)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        JsonObject baseDoDocumento = Documento(cenario, incluirChaveDaFase: true);
        JsonObject enviado = baseDoDocumento.DeepClone().AsObject();
        Banca(enviado, naEtapa)["itensDeConferencia"] = JsonNode.Parse("""[{"chave":"documento","texto":"Conferir"},{"chave":"documento","texto":""}]""");
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, enviado, baseDoDocumento);
        resposta.Errors.Should().ContainSingle().Which.Should().Match<FieldError>(e => e.Field == $"{ponteiro}/itensDeConferencia/1/chave" && e.Error.Code == DocumentoDaConfiguracaoErrorCodes.ChaveRepetida);
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Theory]
    [InlineData(false, "/cronograma/fases/0/bancasRequeridas/0")]
    [InlineData(true, "/etapas/0/bancas/0")]
    public async Task Retificar_ItensInvalidos_AcumulaRecusasSemGravar(bool naEtapa, string ponteiro)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        JsonObject baseDoDocumento = Documento(cenario, incluirChaveDaFase: true);
        JsonObject enviado = baseDoDocumento.DeepClone().AsObject();
        Banca(enviado, naEtapa)["itensDeConferencia"] = JsonNode.Parse("""[{"chave":"primeiro","texto":""},{"chave":"segundo","texto":""}]""");
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, enviado, baseDoDocumento);
        if (naEtapa) resposta.Errors.Should().ContainSingle(e => e.Field == "/etapas" && e.Error.Code == ProcessoSeletivoErrorCodes.ConformidadeInsuficiente);
        resposta.Errors.Where(e => e.Field!.StartsWith(ponteiro, StringComparison.Ordinal)).Select(e => (e.Field, e.Error.Code))
            .Should().Equal(($"{ponteiro}/itensDeConferencia/0/texto", DocumentoDaConfiguracaoErrorCodes.ValorInvalido),
                ($"{ponteiro}/itensDeConferencia/1/texto", DocumentoDaConfiguracaoErrorCodes.ValorInvalido));
        resposta.Errors.Should().HaveCount(naEtapa ? 3 : 2);
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_ModalidadesDaBancaMantida_Aceita(bool naEtapa)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes(duasModalidades: true);
        CadastrosDasVagasDoRascunhoDeTeste.CadastrarModalidades(cenario.Servicos.CadastrosDaRetificacao, [CadastrosVivos.Modalidade("AC"), CadastrosVivos.Modalidade("LB_PPI")]);
        cenario.Servicos.ComModalidades(cenario.Servicos.CadastrosDaRetificacao.Modalidades);
        JsonObject baseDoDocumento = Documento(cenario, incluirChaveDaFase: true);
        Banca(baseDoDocumento, naEtapa)["modalidadesDaConvocacao"] = new JsonArray("AC", "LB_PPI");
        JsonObject enviado = baseDoDocumento.DeepClone().AsObject();
        Banca(enviado, naEtapa)["modalidadesDaConvocacao"] = new JsonArray("LB_PPI", "AC");
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, enviado, baseDoDocumento);
        resposta.Errors.Should().BeEmpty();
        eventos.Should().NotBeEmpty();
        cenario.EntradaCanonicalizada!.Processo.IdentidadesDasBancas.Single(b => b.Lugar == (naEtapa ? LugarDaBanca.Etapa : LugarDaBanca.Fase) && b.Chave.Valor == ChaveDaBanca(cenario, naEtapa))
            .ModalidadesDaConvocacao.Select(m => m.Codigo).Should().Equal("LB_PPI", "AC");
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Retificar_ModalidadesDaBancaMantidaEmFaseProtegida_Recusa(bool naEtapa, bool concluida)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes(duasModalidades: true);
        CadastrosDasVagasDoRascunhoDeTeste.CadastrarModalidades(cenario.Servicos.CadastrosDaRetificacao, [CadastrosVivos.Modalidade("AC"), CadastrosVivos.Modalidade("LB_PPI")]);
        cenario.Servicos.ComModalidades(cenario.Servicos.CadastrosDaRetificacao.Modalidades);
        if (concluida) ConcluirFase(cenario); else IniciarFase(cenario);
        JsonObject anterior = Documento(cenario);
        Banca(anterior, naEtapa)["modalidadesDaConvocacao"] = new JsonArray("AC", "LB_PPI");
        JsonObject enviado = anterior.DeepClone().AsObject();
        Banca(enviado, naEtapa)["modalidadesDaConvocacao"] = new JsonArray("LB_PPI", "AC");
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, enviado, anterior);
        resposta.Errors.Should().Contain(e => e.Error.Code == (concluida ? RetificacaoErrorCodes.FaseConcluidaAlterada : RetificacaoErrorCodes.FaseEmAndamentoAlterada));
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Theory]
    [InlineData(false, "/cronograma/fases/0/bancasRequeridas/0")]
    [InlineData(true, "/etapas/0/bancas/0")]
    public async Task Retificar_LeituraEAlteracoesRecusadas_MantemOrdemDasCausas(bool naEtapa, string ponteiro)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        IniciarFase(cenario);
        JsonObject baseDoDocumento = Documento(cenario, incluirChaveDaFase: true);
        JsonObject enviado = baseDoDocumento.DeepClone().AsObject();
        Banca(enviado, naEtapa)["itensDeConferencia"] = JsonNode.Parse("""[{"chave":"documento","texto":""}]""");
        enviado["classificacao"] = new JsonObject { ["regra"] = "outra" };
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, enviado, baseDoDocumento);
        resposta.Errors.Where(e => e.Field == $"{ponteiro}/itensDeConferencia/0/texto" || e.Field == "/classificacao" || e.Error.Code == RetificacaoErrorCodes.FaseEmAndamentoAlterada)
            .Select(e => e.Error.Code).Should().Equal(DocumentoDaConfiguracaoErrorCodes.ValorInvalido, RetificacaoErrorCodes.AlteracaoAindaNaoAceita, RetificacaoErrorCodes.FaseEmAndamentoAlterada);
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

}
