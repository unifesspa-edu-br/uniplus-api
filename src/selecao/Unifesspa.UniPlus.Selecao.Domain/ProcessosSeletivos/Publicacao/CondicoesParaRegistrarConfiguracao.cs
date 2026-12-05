namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cascata;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Desempate;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que a canonicalização exige da configuração: a referência temporal dos dados, por exemplo, lança quando não resolve, e a
/// configuração inválida viraria exceção em vez de causa nomeada. Cada conferência é independente e devolve a sua causa, com o
/// bloco do documento em que ela se corrige; uma que depende do dado que outra recusa se guarda dentro do próprio predicado.
/// </summary>
internal static class CondicoesParaRegistrarConfiguracao
{
    private static readonly Conferencia[] Conferencias =
    [
        Conferencia.Unica("documentosExigidos", static (configuracao, _) => PendenciasDasExigencias.PendenciaDasExigenciasDocumentais(configuracao)),
        Conferencia.Unica("documentosExigidos", static (configuracao, _) => PendenciasDasExigencias.PendenciaDoFormularioDasExigencias(configuracao)),
        Conferencia.Unica("documentosExigidos", static (configuracao, cadastros) => ProtecaoDasExigencias.PendenciaDoDadoComprovadoForaDoProcesso(configuracao, cadastros.Protecao)),
        Conferencia.Unica("documentosExigidos", static (configuracao, cadastros) => ProtecaoDasExigencias.PendenciaDaProtecaoDasExigencias(configuracao, cadastros.Protecao)),
        new(static (configuracao, cadastros) => DatasDeReferenciaDosDados.Conferir(configuracao, cadastros)),
        new(static (configuracao, cadastros) => RegrasDasModalidadesNaInscricao.Recusas(configuracao, cadastros.DadosDeModalidade)),
        Conferencia.Unica("coleta", static (configuracao, _) => PendenciasDosDados.PendenciaDeDadosCitados(configuracao)),
        Conferencia.Unica("formularios", static (configuracao, cadastros) => PendenciasDosFormularios.PendenciaDeDadoJaColetadoRemovido(configuracao, cadastros.Historico)),
        new(static (configuracao, cadastros) => ConferenciaDasRegrasDosFormularios.Conferir(ConhecimentoDosDados.Da(configuracao, cadastros))),
        Conferencia.Unica("formularios", static (configuracao, _) => PendenciasDosDados.PendenciaDeCampoOpcionalQueAlimentaRegra(configuracao)),
        new(static (configuracao, cadastros) => ConferenciaDaRepeticaoPorGrupo.Conferir(ConhecimentoDosDados.Da(configuracao, cadastros), RepeticaoDaExigencia.DaConfiguracao(configuracao))),
        Conferencia.Unica("formularios", static (configuracao, _) => PendenciasDosFormularios.EdicaoDoEnemSemClassificacaoEnem(configuracao.Coleta.Campos, configuracao.Identidade.OrigemCandidatos ?? default, configuracao.Avaliacao.Classificacao)),
        Conferencia.Unica("formularios", static (configuracao, _) => PendenciasDosDados.PendenciaDeDadoColetadoSemValoresOfertados(configuracao)),
        Conferencia.Unica("fada", static (configuracao, _) => PendenciasDosDados.PendenciaDeMunicipioDoFadaForaDaArea(configuracao)),
        new(static (configuracao, _) => PendenciasDosFormularios.PendenciasDaInscricao(configuracao)),
        Conferencia.Unica("formularios", static (configuracao, _) => PendenciasDosFormularios.PendenciaDoConjuntoBasico(configuracao)),
        Conferencia.Unica("formularios", static (configuracao, _) => PendenciasDosFormularios.PendenciaDaEdicaoDoEnem(configuracao)),
        Conferencia.Unica("formularios", static (configuracao, _) => PendenciasDosFormularios.PendenciaDaFaseDosFormularios(configuracao)),
        new(static (configuracao, _) => PrazosDeEnvioDosFormularios.Causas(configuracao)),
        new(static (configuracao, _) => PendenciasDosFormularios.PendenciasDaIsencao(configuracao)),
        new(static (configuracao, _) => PendenciasDosFormularios.PendenciasDasChamadas(configuracao)),
        new(static (configuracao, _) => PendenciasDosFormularios.PendenciasDaPrimeiraFaseDepoisDaImportacao(configuracao)),
        Conferencia.Unica("formularios", static (configuracao, _) => PendenciasDosFormularios.PendenciaDosItensForaDeSecao(configuracao)),
        Conferencia.Unica("formularios", static (configuracao, _) => PendenciasDosFormularios.PendenciaDosItensEmExcesso(configuracao)),
        Conferencia.Unica("distribuicaoVagas", static (configuracao, _) => RegrasDaDistribuicaoDeVagas.RegraDeAplicabilidadeDivergenteEntreOfertas(configuracao.Vagas.DistribuicaoVagas)),
        Conferencia.Unica("distribuicaoVagas", static (configuracao, _) => RegrasDaDistribuicaoDeVagas.RegraIncoerenteComANatureza(configuracao.Vagas.DistribuicaoVagas)),
        Conferencia.Unica("distribuicaoVagas", static (configuracao, _) => RegrasDaDistribuicaoDeVagas.RemanejamentoIncoerenteComANatureza(configuracao.Vagas.DistribuicaoVagas)),
        Conferencia.Unica("distribuicaoVagas", static (configuracao, _) => PendenciasDaDistribuicaoDeVagas.PendenciaDasCotasDaLeiEntreOfertas(configuracao)),
        Conferencia.Unica("distribuicaoVagas", static (configuracao, _) => ExclusividadeEntreCotaEAcaoAfirmativa.PendenciaDaExclusividadeEntreCotaEAcaoAfirmativa(configuracao)),
        Conferencia.Unica("coleta", static (configuracao, _) => PendenciasDosDados.PendenciaDoGrafoConjunto(configuracao)),
        Conferencia.Unica("classificacao", static (configuracao, _) => PendenciasDoDesempate.PendenciaDosCriteriosDesempate(configuracao)),
    ];

    internal static IReadOnlyList<FieldError> Causas(ConfiguracaoDeclarada configuracao, CadastrosDaConfiguracao cadastros)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(cadastros);

        return
        [
            .. Conferencias.SelectMany(conferencia => conferencia.Pendencias(configuracao, cadastros)),
        ];
    }

    private sealed record Conferencia(Func<ConfiguracaoDeclarada, CadastrosDaConfiguracao, IEnumerable<FieldError>> Pendencias)
    {
        internal static Conferencia Unica(string bloco, Func<ConfiguracaoDeclarada, CadastrosDaConfiguracao, DomainError?> pendencia) =>
            Varias(bloco, (configuracao, cadastros) => pendencia(configuracao, cadastros) is { } causa ? [causa] : []);

        internal static Conferencia Varias(string bloco, Func<ConfiguracaoDeclarada, CadastrosDaConfiguracao, IEnumerable<DomainError>> pendencias) =>
            new((configuracao, cadastros) => pendencias(configuracao, cadastros).Select(pendencia => new FieldError(bloco, pendencia)));
    }
}
