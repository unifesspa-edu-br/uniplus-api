namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class RecursoNaoConfiguradoTests
{
    [Theory(DisplayName = "A fase ou etapa sem recurso não abre prazo, não oferece formulário nem recebe recurso")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FaseOuEtapaSemRecurso_NaoOfereceFormularioNemRecebeRecurso(bool etapa)
    {
        CenarioDoRecurso cenario = new();
        PrazoAAbrir? prazo = CalcularPrazoSemRecurso(etapa);
        prazo.Should().BeNull();
        cenario.Prazos.ListarDoProcessoAsync(CenarioDoRecurso.ProcessoId, Arg.Any<CancellationToken>()).Returns([]);
        cenario.Prazos.ObterDoProcessoAsync(CenarioDoRecurso.ProcessoId, cenario.Prazo.Id, Arg.Any<CancellationToken>()).Returns((PrazoDeRecurso?)null);

        (await cenario.Listar()).Should().BeEmpty();
        (await cenario.ObterFormulario()).Error!.Code.Should().Be(RecursoErrorCodes.PrazoNaoEncontrado);
        (await cenario.Apresentar(CenarioDoRecurso.Pedido())).Error!.Code.Should().Be(RecursoErrorCodes.PrazoNaoEncontrado);
    }

    private static PrazoAAbrir? CalcularPrazoSemRecurso(bool etapa)
    {
        CenarioDaPublicacaoDoProdutoDoEdital publicacao = new();
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = publicacao.ParNaMesmaFase();
        FaseCronograma fase = publicacao.Recursos.FaseSemRecurso(preliminar, definitivo);
        Guid itemId = etapa ? AcrescentarEtapaSemRecurso(publicacao, fase) : preliminar.Id;
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo de seleção");
        CalculoDoPrazoDeRecurso calculo = new(new ResolvedorFusoDeTeste());

        Result<PrazoAAbrir?> resultado = calculo.Calcular(Guid.CreateVersion7(), publicacao.Envelope(processo, [fase]), itemId,
            CenarioDaPublicacaoDoProdutoDoEdital.Agora);
        resultado.Errors.Should().BeEmpty();
        return resultado.Value;
    }

    private static Guid AcrescentarEtapaSemRecurso(CenarioDaPublicacaoDoProdutoDoEdital publicacao, FaseCronograma fase)
    {
        ProdutoDaEtapa item = ProdutoDaEtapa.Criar(CenarioDaPublicacaoDoProdutoDoEdital.Materia, PapelDaPublicacaoPrevista.Preliminar);
        TipoEtapaSnapshot tipo = TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "ANALISE_DOCUMENTAL", "Análise documental",
            admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!;
        EtapaProcesso etapa = EtapaProcesso.Criar(ChaveLocal.Criar("etapa_analise_documental").Value!,
            new IdentificacaoDaEtapa("Análise documental", CaraterEtapa.Classificatoria, tipo, Ordem: 1, fase.Codigo),
            new DeclaracaoDaAvaliacaoDaEtapa(1m, null, 10m, null, FormaDeAvaliacao.Objetiva, null, null)).Value!;
        etapa.DefinirProdutos([item]).IsSuccess.Should().BeTrue();
        publicacao.EtapasComItens.Add(etapa);
        return item.Id;
    }
}
