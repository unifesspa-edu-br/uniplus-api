namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PublicacaoTodasAsRecusasTests
{
    [Fact]
    public void DadosCitados_MesmoDadoEmDuasClausulas_DevolveCadaClausula()
    {
        JsonElement valor = JsonSerializer.SerializeToElement(true);
        CondicaoRegraDerivacao primeira = CondicaoRegraDerivacao.Criar(0, "AUSENTE", Operador.Igual, valor).Value!;
        CondicaoRegraDerivacao segunda = CondicaoRegraDerivacao.Criar(1, "AUSENTE", Operador.Igual, valor).Value!;
        RegraDerivacaoConfigurada regra = RegraDerivacaoConfigurada.Criar(0, null, [primeira, segunda]).Value!;
        ConfiguracaoDerivacaoDado calculo = ConfiguracaoDerivacaoDado.Criar("CALCULO", [regra]).Value!;
        ConfiguracaoDeclarada original = ProcessoConformeFactory.Criar().Declaracao();
        ConfiguracaoDeclarada configuracao = original.ComColeta(ApoioDaColetaComCalculos.ComCalculos(original, [calculo]));
        PendenciasDosDados.RecusasDeDadosCitados(configuracao, null).Select(c => (c.Field, c.Error.Code)).Should().Equal(
            ("coleta.calculosDosDados[0].regras[0].quando[0]", DadoColetadoErrorCodes.PrecondicaoCitaDadoNaoColetado),
            ("coleta.calculosDosDados[0].regras[0].quando[1]", DadoColetadoErrorCodes.PrecondicaoCitaDadoNaoColetado));
    }
    [Fact]
    public void Publicacao_DadosDaInscricaoRetirados_DevolveItensAntesDoGrupo()
    {
        CenarioDeRetificacaoDeTeste.Cenario cenario = CenarioDeRetificacaoDeTeste.Publicado();
        cenario.Processo.DefinirItens([], grupos: []).IsSuccess.Should().BeTrue();
        CondicoesParaRegistrarConfiguracao.Causas(cenario.Processo.Declaracao(), cenario.Cadastros)
            .Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
                ("formularios", "Retificacao.DadoJaColetadoRemovido"),
                ("formularios", "Retificacao.DadoJaColetadoRemovido"),
                ("formularios", "Retificacao.DadoJaColetadoRemovido"));
    }

    [Fact]
    public void Publicacao_DoisFormulariosSemFase_DevolveAmbasAsRecusas()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        processo.DefinirFormulario(PapelDoFormularioDeTeste.Habilitacao, null, null,
            FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao)).IsSuccess.Should().BeTrue();
        processo.DefinirFormulario(PapelDoFormularioDeTeste.IsencaoTaxa, null, null,
            FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.IsencaoTaxa)).IsSuccess.Should().BeTrue();
        CondicoesParaRegistrarConfiguracao.Causas(processo.Declaracao(), CadastrosDeTeste.Padrao)
            .Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
                ("formularios", FormularioProcessoErrorCodes.SemFase),
                ("formularios", FormularioProcessoErrorCodes.SemFase));
    }

    [Fact]
    public void Publicacao_DoisItensForaDeSecao_DevolveAmbasAsRecusas()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        int ordem = FormularioDeTeste.PrimeiraOrdemDeInscricao;
        DadoColetado primeiro = DadoColetadoDeTeste.Coletando("DADO_A", ordem).Construir();
        DadoColetado segundo = DadoColetadoDeTeste.Coletando("DADO_B", ordem + 1).Construir();
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Inscricao,
            [primeiro, segundo, .. FormularioDeTeste.DadosBasicos()]).IsSuccess.Should().BeTrue();
        CondicoesParaRegistrarConfiguracao.Causas(processo.Declaracao(), CadastrosDeTeste.Para(processo))
            .Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
                ("formularios", FormularioProcessoErrorCodes.ItemForaDeSecao),
                ("formularios", FormularioProcessoErrorCodes.ItemForaDeSecao));
    }

    [Fact]
    public void Publicacao_DoisDadosSemOpcoes_DevolveAmbasAsRecusas()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        processo.DefinirAtendimentoEspecializado(AtendimentoEspecializado.Criar([], [], []).Value!).IsSuccess.Should().BeTrue();
        processo.DefinirItensComFaseDeInscricao([DadoDeEscolha("CONDICAO_ATENDIMENTO", 0),
            DadoDeEscolha("RECURSO_ACESSIBILIDADE", 1)]).IsSuccess.Should().BeTrue();
        CondicoesParaRegistrarConfiguracao.Causas(processo.Declaracao(), CadastrosDeTeste.Para(processo))
            .Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
                ("formularios", "ProcessoSeletivo.DadoColetadoSemValoresOfertados"),
                ("formularios", "ProcessoSeletivo.DadoColetadoSemValoresOfertados"));
    }

    private static DadoColetado DadoDeEscolha(string codigo, int ordem) =>
        DadoColetadoDeTeste.Coletando(codigo, ordem).DoTipo(TipoDeCampo.EscolhaMultipla).Construir();
}
