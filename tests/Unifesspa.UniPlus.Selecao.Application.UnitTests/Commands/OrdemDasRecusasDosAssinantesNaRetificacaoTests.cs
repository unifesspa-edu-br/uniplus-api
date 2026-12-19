namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaRetificacaoDeProduto;

public sealed class OrdemDasRecusasDosAssinantesNaRetificacaoTests
{
    [Fact]
    public async Task Retificar_AssinantesDeItemPublicadoEBancaComDesignacao_OrdenaTodasAsRecusas()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        JsonObject anterior = PrepararDocumento(cenario);
        JsonObject enviado = anterior.DeepClone().AsObject();
        enviado["cronograma"]!["fases"]![0]!["bancasRequeridas"]!.AsArray().Clear();
        enviado["cronograma"]!["fases"]![0]!["assinantes"] = new JsonArray("conta_a");
        enviado["etapas"]![0]!["nome"] = "Outra etapa";
        (Result resposta, _) = await RetificarAsync(cenario, enviado, anterior);
        ConferirRecusas(resposta);
    }

    [Fact]
    public async Task Retificar_AssinanteInativaEOutrasRecusas_OrdenaTodasAsRecusas()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        JsonObject anterior = PrepararDocumento(cenario);
        JsonObject enviado = anterior.DeepClone().AsObject();
        enviado["cronograma"]!["fases"]![0]!["bancasRequeridas"]!.AsArray().Clear();
        enviado["cronograma"]!["fases"]![0]!["assinantes"] = new JsonArray("conta_a");
        enviado["etapas"]![0]!["nome"] = "Outra etapa";
        cenario.Servicos.CadastroDeAssinantes.ListarPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([new AssinanteView("conta_a", "Pessoa fictícia", Guid.CreateVersion7(), false, false)]);
        (Result resposta, _) = await RetificarAsync(cenario, enviado, anterior);
        ConferirRecusasComInativa(resposta);
    }

    private static void ConferirRecusasComInativa(Result resposta) =>
        resposta.Errors.Select(erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("/cronograma/fases/0/publicacoesPrevistas/0/bancaResponsavelChave", "DocumentoDaConfiguracao.ChaveInexistente"),
            ("/cronograma/fases/0/publicacoesPrevistas/0/bancasQuePublicamChaves/0", "DocumentoDaConfiguracao.ChaveInexistente"),
            ("/cronograma/fases/0/bancasRequeridas", "Cronograma.RecursoSemBanca"),
            ("/cronograma/fases/0/bancasRequeridas", "ProcessoSeletivo.HomologacaoDasInscricoesSemBanca"),
            ("/cronograma/fases/0/assinantes/0", "Assinantes.Inativo"),
            ("/etapas/0/nome", "Retificacao.AlteracaoAindaNaoAceita"),
            ("/cronograma/fases/0/bancasRequeridas", "Retificacao.FaseConcluidaAlterada"),
            ("/cronograma/fases/0/assinantes", "Retificacao.ItemExecutadoComAssinaturaAlterada"),
            ("/cronograma/fases/0/bancasRequeridas", "Retificacao.BancaComDesignacaoNaoSai"));

    private static void ConferirRecusas(Result resposta) =>
        resposta.Errors.Select(erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("/cronograma/fases/0/publicacoesPrevistas/0/bancaResponsavelChave", "DocumentoDaConfiguracao.ChaveInexistente"),
            ("/cronograma/fases/0/publicacoesPrevistas/0/bancasQuePublicamChaves/0", "DocumentoDaConfiguracao.ChaveInexistente"),
            ("/cronograma/fases/0/bancasRequeridas", "Cronograma.RecursoSemBanca"),
            ("/cronograma/fases/0/bancasRequeridas", "ProcessoSeletivo.HomologacaoDasInscricoesSemBanca"),
            ("/cronograma/fases/0/assinantes/0", "Assinantes.NaoCadastrado"),
            ("/etapas/0/nome", "Retificacao.AlteracaoAindaNaoAceita"),
            ("/cronograma/fases/0/bancasRequeridas", "Retificacao.FaseConcluidaAlterada"),
            ("/cronograma/fases/0/assinantes", "Retificacao.ItemExecutadoComAssinaturaAlterada"),
            ("/cronograma/fases/0/bancasRequeridas", "Retificacao.BancaComDesignacaoNaoSai"));

    private static JsonObject PrepararDocumento(CenarioDeRetificacaoPublicada cenario)
    {
        FaseCronograma fase = cenario.Processo.CronogramaFases.Single();
        BancaRequerida banca = fase.BancasRequeridas.Single();
        ((IProdutoPublicado)fase.Produtos.Single(p => p.Papel == PapelDaPublicacaoPrevista.Definitivo)).AtualizarBanca(banca.Chave.Valor);
        fase.Produtos.Single(p => p.Papel == PapelDaPublicacaoPrevista.Definitivo).DefinirBancasQuePublicam([banca.Chave]);
        FaseCronograma publicada = FasesDoCronogramaDeTeste.CopiaDaFase(fase);
        publicada.IncluirBancas([banca]);
        cenario.ComCronogramaPublicado([publicada]);
        ConcluirFase(cenario);
        cenario.Servicos.ComposicaoDasBancas.ResumirAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, ResumoDaComposicaoDaBanca> { [banca.Id] = new(true, false, 0, 0) });
        return DocumentoComReferencias(cenario, banca);
    }

    private static JsonObject DocumentoComReferencias(CenarioDeRetificacaoPublicada cenario, BancaRequerida banca)
    {
        JsonObject documento = Documento(cenario);
        JsonNode produto = documento["cronograma"]!["fases"]![0]!["publicacoesPrevistas"]![0]!;
        produto["bancaResponsavelChave"] = banca.Chave.Valor;
        produto["bancasQuePublicamChaves"] = new JsonArray(banca.Chave.Valor);
        documento["etapas"]![0]!["nome"] = "Etapa";
        return documento;
    }
}
