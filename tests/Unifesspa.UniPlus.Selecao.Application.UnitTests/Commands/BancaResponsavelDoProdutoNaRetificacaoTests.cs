namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaRetificacaoDeProduto;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class BancaResponsavelDoProdutoNaRetificacaoTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Retificar_ItemSemPublicacao_GravaBancaOuRetirada(bool naEtapa, bool retirar)
    {
        CenarioDeRetificacaoPublicada cenario = Cenario(retirar);
        JsonObject anterior = Documento(cenario);
        JsonObject itemAnterior = Item(anterior, naEtapa);
        string chave = Chave(cenario.Processo, naEtapa);
        if (retirar) itemAnterior["bancaResponsavelChave"] = chave;
        JsonObject enviado = anterior.DeepClone().AsObject();
        if (retirar) Item(enviado, naEtapa).Remove("bancaResponsavelChave");
        else Item(enviado, naEtapa)["bancaResponsavelChave"] = chave;
        (Result resposta, _) = await RetificarAsync(cenario, enviado, anterior);
        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(erro => erro.Error.Message)));
        Produto(cenario.EntradaCanonicalizada!.Processo, naEtapa).BancaResponsavelChave.Should().Be(retirar ? null : chave);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Retificar_FaseIniciadaOuConcluida_Recusa(bool naEtapa, bool concluida)
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        if (concluida) ConcluirFase(cenario); else IniciarFase(cenario);
        JsonObject anterior = Documento(cenario);
        JsonObject enviado = anterior.DeepClone().AsObject();
        Item(enviado, naEtapa)["bancaResponsavelChave"] = Chave(cenario.Processo, naEtapa);
        (Result resposta, _) = await RetificarAsync(cenario, enviado, anterior);
        resposta.Errors.Should().Contain(erro => erro.Error.Code == (concluida ? RetificacaoErrorCodes.FaseConcluidaAlterada : RetificacaoErrorCodes.FaseEmAndamentoAlterada));
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_ItemPublicado_Recusa(bool naEtapa)
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        PublicarItem(cenario, naEtapa);
        JsonObject anterior = Documento(cenario);
        JsonObject enviado = anterior.DeepClone().AsObject();
        Item(enviado, naEtapa)["bancaResponsavelChave"] = Chave(cenario.Processo, naEtapa);
        (Result resposta, _) = await RetificarAsync(cenario, enviado, anterior);
        resposta.Errors.Should().Contain(erro => erro.Error.Code == RetificacaoErrorCodes.AlteracaoAindaNaoAceita && erro.Error.Message.Contains("já foi publicado", StringComparison.Ordinal));
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact(DisplayName = "Trocar a banca de um item já publicado é recusado mesmo com as publicações em outra ordem")]
    public async Task Retificar_ItemPublicadoComPublicacoesEmOutraOrdem_RecusaNaPosicaoEnviada()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        PublicarItem(cenario, naEtapa: false);
        JsonObject anterior = Documento(cenario);
        anterior["cronograma"]!["fases"]![0]!["publicacoesPrevistas"] = new JsonArray(Publicacao("DEFINITIVO"), Publicacao("PRELIMINAR"));
        JsonObject enviado = anterior.DeepClone().AsObject();
        JsonObject publicado = Publicacao("DEFINITIVO");
        publicado["bancaResponsavelChave"] = Chave(cenario.Processo, naEtapa: false);
        enviado["cronograma"]!["fases"]![0]!["publicacoesPrevistas"] = new JsonArray(Publicacao("PRELIMINAR"), publicado);
        (Result resposta, _) = await RetificarAsync(cenario, enviado, anterior);
        resposta.Errors.Should().Contain(erro => erro.Field == "/cronograma/fases/0/publicacoesPrevistas/1/bancaResponsavelChave"
            && erro.Error.Message.Contains("já foi publicado", StringComparison.Ordinal));
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    private static JsonObject Publicacao(string papel) => new() { ["atoCodigo"] = "RESULTADO_CLASSIFICACAO", ["papel"] = papel };

    [Fact]
    public async Task Retificar_BancaInexistente_RecusaNoPonteiro()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        JsonObject anterior = Documento(cenario);
        JsonObject enviado = anterior.DeepClone().AsObject();
        Item(enviado, false)["bancaResponsavelChave"] = "inexistente";
        (Result resposta, _) = await RetificarAsync(cenario, enviado, anterior);
        resposta.Errors.Should().Contain(erro => erro.Error.Code.EndsWith("ChaveInexistente", StringComparison.Ordinal) && erro.Field == "/cronograma/fases/0/publicacoesPrevistas/0/bancaResponsavelChave");
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    private static JsonObject Item(JsonObject documento, bool naEtapa) =>
        (naEtapa ? documento["etapas"]![0] : documento["cronograma"]!["fases"]![0])!["publicacoesPrevistas"]![0]!.AsObject();

    private static string Chave(ProcessoSeletivo processo, bool naEtapa) => naEtapa
        ? processo.Etapas.Single().Bancas.Single().Chave.Valor
        : processo.CronogramaFases.Single().BancasRequeridas.Single(banca => banca.Tipo.Codigo == TipoDeBanca.HomologacaoDasInscricoes).Chave.Valor;

    private static IProdutoPublicado Produto(ProcessoSeletivo processo, bool naEtapa) => naEtapa
        ? processo.Etapas.Single().Produtos.Single() : processo.CronogramaFases.Single().Produtos.Single(p => p.Papel == PapelDaPublicacaoPrevista.Definitivo);

    private static void PublicarItem(CenarioDeRetificacaoPublicada cenario, bool naEtapa)
    {
        FaseCronograma fase = cenario.Processo.CronogramaFases.Single();
        EtapaProcesso etapa = cenario.Processo.Etapas.Single();
        IdentidadeDoItemDoEdital item = naEtapa ? IdentidadeDoItemDoEdital.DaEtapa(etapa, etapa.Produtos.Single()) : IdentidadeDoItemDoEdital.DaFase(fase, fase.Produtos.Single(p => p.Papel == PapelDaPublicacaoPrevista.Definitivo));
        AtoDoProcesso ato = AtoDoProcesso.Registrar(new NovoAtoDoProcesso(Guid.CreateVersion7(), cenario.Processo.Id, item.AtoCodigo, "Resultado", "1/2026", new DateOnly(2026, 1, 1), "Direção", "ceps", "processo", Guid.CreateVersion7(), [], PublicacaoDoItem: PublicacaoDoItemDoEdital.Original(item, 1)), Agora).Value!;
        cenario.Servicos.Atos.ListarDoProcessoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns([ato]);
    }
}
