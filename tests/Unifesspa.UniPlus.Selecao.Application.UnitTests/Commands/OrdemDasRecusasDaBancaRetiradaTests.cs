namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaRetificacaoDeProduto;

public sealed class OrdemDasRecusasDaBancaRetiradaTests
{
    [Fact]
    public async Task Retificar_TrocaBancaDeEtapaParaFase_RecusaChaveRetirada()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        string chave = cenario.Processo.Etapas.Single().Bancas.Single().Chave.Valor;
        JsonObject anterior = Documento(cenario);
        JsonObject enviado = anterior.DeepClone().AsObject();
        enviado["etapas"]![0]!["bancas"]!.AsArray().Clear();
        enviado["cronograma"]!["fases"]![0]!["bancasRequeridas"]!.AsArray().Add(BancaDeclarada(chave));
        (Result resposta, _) = await RetificarAsync(cenario, enviado, anterior);
        resposta.Errors.Should().Contain(erro => erro.Field == "/cronograma/fases/0/bancasRequeridas/1/chave"
            && erro.Error.Code == "DocumentoDaConfiguracao.ChaveRepetida"
            && erro.Error.Message == "Esta chave pertence a uma banca retirada e não pode ser reutilizada.");
    }

    [Fact]
    public async Task Retificar_RetiradaComReferenciasFaseIniciadaDesignacaoEAlteracao_OrdenaTodasAsRecusas()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        JsonObject anterior = DocumentoDaFasePublicadaComDesignacao(cenario);
        JsonObject enviado = anterior.DeepClone().AsObject();
        enviado["cronograma"]!["fases"]![0]!["bancasRequeridas"]!.AsArray().Clear();
        enviado["etapas"]![0]!["nome"] = "Outra etapa";
        (Result resposta, _) = await RetificarAsync(cenario, enviado, anterior);
        resposta.Errors.Select(erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("/cronograma/fases/0/publicacoesPrevistas/0/bancaResponsavelChave", "DocumentoDaConfiguracao.ChaveInexistente"),
            ("/cronograma/fases/0/publicacoesPrevistas/0/bancasQuePublicamChaves/0", "DocumentoDaConfiguracao.ChaveInexistente"),
            ("/cronograma/fases/0/bancasRequeridas", "Cronograma.RecursoSemBanca"),
            ("/cronograma/fases/0/bancasRequeridas", "ProcessoSeletivo.HomologacaoDasInscricoesSemBanca"),
            ("/etapas/0/nome", "Retificacao.AlteracaoAindaNaoAceita"),
            ("/cronograma/fases/0/bancasRequeridas", "Retificacao.FaseEmAndamentoAlterada"),
            ("/cronograma/fases/0/bancasRequeridas", "Retificacao.BancaComDesignacaoNaoSai"));
    }

    private static JsonObject DocumentoDaFasePublicadaComDesignacao(CenarioDeRetificacaoPublicada cenario)
    {
        FaseCronograma fase = cenario.Processo.CronogramaFases.Single();
        BancaRequerida banca = fase.BancasRequeridas.Single();
        ((IProdutoPublicado)fase.Produtos.Single(p => p.Papel == PapelDaPublicacaoPrevista.Definitivo)).AtualizarBanca(banca.Chave.Valor);
        fase.Produtos.Single(p => p.Papel == PapelDaPublicacaoPrevista.Definitivo).DefinirBancasQuePublicam([banca.Chave]);
        FaseCronograma publicada = FasesDoCronogramaDeTeste.CopiaDaFase(fase);
        publicada.IncluirBancas([banca]);
        cenario.ComCronogramaPublicado([publicada]);
        IniciarFase(cenario);
        cenario.Servicos.ComposicaoDasBancas.ResumirAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, ResumoDaComposicaoDaBanca> { [banca.Id] = new(true, false, 0, 0) });
        return DocumentoDaFaseComReferencias(cenario, banca);
    }

    private static JsonObject DocumentoDaFaseComReferencias(CenarioDeRetificacaoPublicada cenario, BancaRequerida banca)
    {
        JsonObject documento = Documento(cenario);
        JsonNode produto = documento["cronograma"]!["fases"]![0]!["publicacoesPrevistas"]![0]!;
        produto["bancaResponsavelChave"] = banca.Chave.Valor;
        produto["bancasQuePublicamChaves"] = new JsonArray(banca.Chave.Valor);
        documento["etapas"]![0]!["nome"] = "Etapa";
        return documento;
    }

    [Fact]
    public async Task Retificar_BancaRetiradaCitadaEmDoisCampos_RetornaSequenciaCompleta()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        string chave = cenario.Processo.Etapas.Single().Bancas.Single().Chave.Valor;
        ProdutoDaEtapa produto = cenario.Processo.Etapas.Single().Produtos.Single();
        ((IProdutoPublicado)produto).AtualizarBanca(chave);
        produto.DefinirBancasQuePublicam([ChaveLocal.Criar(chave).Value]);
        JsonObject anterior = DocumentoComReferencias(cenario, chave);
        JsonObject enviado = anterior.DeepClone().AsObject();
        enviado["etapas"]![0]!["bancas"]!.AsArray().Clear();
        enviado["etapas"]![0]!["nome"] = "Outra etapa";
        (Result resposta, _) = await RetificarAsync(cenario, enviado, anterior);
        resposta.Errors.Select(erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("/etapas/0/publicacoesPrevistas/0/bancaResponsavelChave", "DocumentoDaConfiguracao.ChaveInexistente"),
            ("/etapas/0/publicacoesPrevistas/0/bancasQuePublicamChaves/0", "DocumentoDaConfiguracao.ChaveInexistente"),
            ("/etapas/0/nome", "Retificacao.AlteracaoAindaNaoAceita"));
    }

    private static JsonObject DocumentoComReferencias(CenarioDeRetificacaoPublicada cenario, string chave)
    {
        JsonObject documento = Documento(cenario);
        documento["etapas"]![0]!["nome"] = "Etapa";
        JsonNode item = documento["etapas"]![0]!["publicacoesPrevistas"]![0]!;
        item["bancaResponsavelChave"] = chave;
        item["bancasQuePublicamChaves"] = new JsonArray(chave);
        return documento;
    }
}
