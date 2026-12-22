namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste;

/// <summary>A configuração lida com as fases, as etapas e as exigências que o teste do aviso declara.</summary>
internal static class ApoioDosAvisosDasExigencias
{
    internal static ConfiguracaoDeclarada Configuracao(
        IReadOnlyList<FaseCronograma> fases, IReadOnlyList<DocumentoExigido> exigencias, IReadOnlyList<RegraDeComprovacao> regras,
        IReadOnlyList<EtapaProcesso>? etapas = null, OrigemNoDocumento? origem = null)
    {
        ConfiguracaoDeclarada raiz = Lida(fases, etapas ?? [], origem ?? OrigemNoDocumento.Identidade);
        return new ConfiguracaoDeclarada(
            raiz.Identidade, raiz.Cronograma, raiz.Avaliacao, raiz.Vagas, new ExigenciasDeclaradas(exigencias, regras),
            raiz.Coleta, raiz.DivulgacaoETaxa)
        {
            Origem = raiz.Origem,
        };
    }
}
