namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

public sealed class SequenciaDasCausasDosRecursosTests
{
    [Fact]
    public void Recursos_ProcedimentosEFormularios_SaemNaOrdemCompleta()
    {
        ConfiguracaoDeclarada configuracao = Configuracao();
        ContextoDaConferencia contexto = ContextoDaConferencia.De(configuracao, CadastrosDeTeste.Padrao);
        IEnumerable<FieldError> causas = CausasQueImpedemCongelar.Assuntos.Single(a => a.Nome == NomeDoAssunto.Recursos).Causas(contexto);

        causas.Select(c => (c.Field, c.Error.Code)).Should().Equal(
            ("etapas[0].recursos", CodigosDoProcedimentoDeRecurso.DaEtapa.Ausente),
            ("etapas[1].recursos", CodigosDoProcedimentoDeRecurso.DaEtapa.Ausente),
            ("fases[0].regraRecurso", CodigosDoProcedimentoDeRecurso.DaFase.Ausente),
            ("fases[1].regraRecurso", CodigosDoProcedimentoDeRecurso.DaFase.Ausente),
            ("etapas[0].recursos[0].formularioCodigo", FormularioDoRecursoErrorCodes.NaoDeclarado),
            ("etapas[1].recursos[0].formularioCodigo", FormularioDoRecursoErrorCodes.NaoDeclarado),
            ("fases[0].regraRecurso.formularioCodigo", FormularioDoRecursoErrorCodes.NaoDeclarado),
            ("fases[1].regraRecurso.formularioCodigo", FormularioDoRecursoErrorCodes.NaoDeclarado));
    }

    private static ConfiguracaoDeclarada Configuracao()
    {
        ConfiguracaoDeclarada baseDeclarada = ProcessoConformeFactory.Criar().Declaracao();
        CronogramaDeclarado anterior = baseDeclarada.Cronograma;
        CronogramaDeclarado cronograma = new(anterior.Localidade, anterior.AlgoritmoContagemPrazo, [Fase("PRIMEIRA", 1), Fase("SEGUNDA", 2)]);
        AvaliacaoDeclarada avaliacao = new([Etapa(), Etapa()], baseDeclarada.Avaliacao.CriteriosDesempate, baseDeclarada.Avaliacao.Classificacao);
        return new(baseDeclarada.Identidade, cronograma, avaliacao, baseDeclarada.Vagas, baseDeclarada.Exigencias, baseDeclarada.Coleta, baseDeclarada.DivulgacaoETaxa);
    }

    private static EtapaProcesso Etapa() => PendenciasDosProcedimentosDeRecursoTests.EtapaComJanela(
        ProcedimentosDeRecurso.Nenhum, TipoMotivoDeDecisao.Classificacao.Codigo());

    private static FaseCronograma Fase(string codigo, int ordem)
    {
        ProdutoDaFase preliminar = ModeloDeFase.Preliminar("RESULTADO");
        ModeloDeFase modelo = new(codigo, ordem)
        {
            RegraRecurso = ModeloDeFase.RecursoAncoradoEm(preliminar.Id),
            TiposDeDecisao = [TipoMotivoDeDecisao.Classificacao.Codigo()],
        };
        return modelo.Publicando(preliminar, ModeloDeFase.Definitivo("RESULTADO")).Criar();
    }
}
