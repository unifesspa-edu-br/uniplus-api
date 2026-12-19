namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class IdentificadoresNaConferenciaDasRegrasTests
{
    [Theory]
    [InlineData(0, GrafoFormularioErrorCodes.CitaDadoNaoConhecido, "formularios[0].itens[0].exibicao[0][0].codigoDoDado")]
    [InlineData(1, GrafoFormularioErrorCodes.CitaDadoPosterior, "formularios[0].itens[0].exibicao[0][0].codigoDoDado")]
    [InlineData(2, GrafoFormularioErrorCodes.GrafoComCiclo, "formularios[0]")]
    [InlineData(3, GrafoFormularioErrorCodes.CitaDadoDeMembroForaDoGrupo, "formularios[0].itens[0].exibicao[0][0].codigoDoDado")]
    public void Conferir_RegraRecusada_IdentificaFormulario(int caso, string codigo, string campo)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", out _);
        ColetaDoFormulario coleta = Coleta(processo, caso);
        ConhecimentoDosDados conhecimento = new([coleta], CatalogoDosDadosCitados.Vazio, processo.CronogramaFases);
        IReadOnlyList<FieldError> causas = ConferenciaDasRegrasDosFormularios.Conferir(conhecimento);
        FieldError recusa = IdentificacaoDosItensDaCausa.Identificar(causas, processo.Declaracao()).Single(c => c.Error.Code == codigo);
        recusa.Field.Should().Be(campo);
        recusa.Identificadores.Should().Equal(new IdentificadorDoItem("formularios", "INSCRICAO"));
    }

    [Fact]
    public void Conferir_DadoAusenteDeVersaoPublicada_IdentificaFormulario()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", out _);
        processo.DefinirItens([DadoColetadoDeTeste.Coletando("ALVO", 0).Construir()], papel: PapelDoFormularioDeTeste.Habilitacao).IsSuccess.Should().BeTrue();
        DadosDasVersoesPublicadas publicadas = VersoesPublicadasDeTeste.SoAVigente(processo);
        FaseCronograma posterior = FasePosterior();
        ColetaDoFormulario[] coletas = [.. OrdemDaConfiguracao.Formularios(processo.Declaracao().Coleta.Formularios)
            .Where(f => f.Codigo.Valor is "INSCRICAO" or "HABILITACAO")
            .Select(f => ColetaParaVersao(f, posterior))];
        ConhecimentoDosDados conhecimento = new(coletas, CatalogoDosDadosCitados.Vazio, [.. processo.CronogramaFases, posterior])
        { Publicadas = HistoricoDasVersoesPublicadas.Lido(publicadas) };
        IReadOnlyList<FieldError> causas = ConferenciaDasRegrasDosFormularios.Conferir(conhecimento);
        FieldError recusa = IdentificacaoDosItensDaCausa.Identificar(causas, processo.Declaracao()).Single(c => c.Error.Code == "Retificacao.DadoAusenteDeVersaoPublicada");
        recusa.Field.Should().Be("formularios[0].itens[0].exibicao[0][0].codigoDoDado");
        recusa.Identificadores.Should().Equal(new IdentificadorDoItem("formularios", "HABILITACAO"));
    }

    private static ColetaDoFormulario ColetaParaVersao(FormularioProcesso formulario, FaseCronograma posterior) =>
        formulario.Codigo.Valor == "INSCRICAO"
            ? new(formulario.Declarado, [new("NOVO", 0, null, [])], [], [], [])
            : new(formulario.Declarado with { FaseId = posterior.Id }, [new("ALVO", 0, null, ["NOVO"])], [], [], [],
                Regras: [new("itens[0]", [new("NOVO", "exibicao[0][0].codigoDoDado")], null, 0)]);

    private static FaseCronograma FasePosterior() => FaseCronograma.Criar(ChaveLocal.Criar("fase_posterior").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.NewGuid(), "HABILITACAO", OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(2, new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 2, 2, 0, 0, 0, TimeSpan.Zero), UnidadesDeTeste.Ceps),
        new PublicacoesDaFase([ProdutoDaFase.Criar("HABILITACAO", PapelDaPublicacaoPrevista.Definitivo)], null), []).Value!;

    private static ColetaDoFormulario Coleta(ProcessoSeletivo processo, int caso)
    {
        ItemDoGrafo[] itens = caso switch
        {
            0 or 3 => [new("A", 1, null, ["B"])],
            1 => [new("A", 1, null, ["B"]), new("B", 2, null, [])],
            _ => [new("A", 1, null, ["B"]), new("B", 2, null, ["A"])],
        };
        GrupoDoGrafo[] grupos = caso == 3 ? [new("GRUPO", 0, null, [], [new("B", 0, null, [])])] : [];
        RegraDoFormulario[] regras = [new("itens[0]", [new("B", "exibicao[0][0].codigoDoDado")], null, 1)];
        return new(FormularioDeTeste.DaInscricao(processo).Declarado, itens, grupos, [], [], Regras: regras);
    }
}
