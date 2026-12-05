namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Publicacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class CondicoesParaRegistrarConfiguracaoTests
{
    private const string DadoSemValoresOfertados = "ProcessoSeletivo.DadoColetadoSemValoresOfertados";

    [Fact(DisplayName = "O processo conforme não tem causa a corrigir antes de canonicalizar")]
    public void ProcessoConforme_NaoTemCausa()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();

        CondicoesParaRegistrarConfiguracao.Causas(processo.Declaracao(), CadastrosDeTeste.Para(processo)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Conferências independentes acumulam as causas na ordem em que são aplicadas")]
    public void ConferenciasIndependentes_AcumulamAsCausasNaOrdem()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        DadoColetado edicaoDoEnem = DadoColetadoDeTeste.Coletando(EdicaoDoEnem.Dado, 1)
            .ComRotulo("Edição do ENEM")
            .DoTipo(TipoDeCampo.EscolhaMultipla)
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComOrigem(OrigemValoresColeta.OpcoesDoProcesso)
            .Construir();
        processo.DefinirItensComFaseDeInscricao([DadoDosMunicipiosDoFada(), edicaoDoEnem]).IsSuccess.Should().BeTrue();

        IReadOnlyList<FieldError> causas = CondicoesParaRegistrarConfiguracao.Causas(processo.Declaracao(), CadastrosDeTeste.Para(processo));

        causas.Select(static causa => (causa.Field, causa.Error.Code)).Should().Equal(
            ("formularios", FormularioProcessoErrorCodes.EdicaoDoEnemSemClassificacaoEnem),
            ("formularios", DadoSemValoresOfertados));
    }

    [Fact(DisplayName = "A causa de uma regra não esconde a das outras: a regra que lê o dado recusado é que se guarda")]
    public void CausaDeUmaRegra_NaoEscondeAsOutras()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        processo.DefinirItensComFaseDeInscricao([DadoDosMunicipiosDoFada()]).IsSuccess.Should().BeTrue();

        CondicoesParaRegistrarConfiguracao.Causas(processo.Declaracao(), CadastrosDeTeste.Para(processo))
            .Select(static causa => causa.Error.Code).Should().Equal(DadoSemValoresOfertados);
    }

    private static DadoColetado DadoDosMunicipiosDoFada() => DadoColetadoDeTeste.Coletando("MUNICIPIO_EM_AREA_FADA", 0)
        .ComRotulo("Município")
        .DoTipo(TipoDeCampo.EscolhaUnica)
        .ComObrigatoriedade(Obrigatoriedade.Sempre)
        .ComOrigem(OrigemValoresColeta.MunicipiosDoFada)
        .Construir();
}
