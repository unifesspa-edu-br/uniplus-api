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
        new(static (configuracao, _) => ExigenciasSemRegraDeDocumento.Recusas(configuracao)),
        new(static (configuracao, _) => PendenciasDasExigencias.PendenciasDasExigenciasDocumentais(configuracao)),
        new(static (configuracao, _) => PendenciasDasExigencias.PendenciasDoFormularioDasExigencias(configuracao)),
        new(static (configuracao, cadastros) => ProtecaoDasExigencias.RecusasDoDadoComprovadoForaDoProcesso(configuracao, cadastros.Protecao)),
        new(static (configuracao, cadastros) => ProtecaoDasExigencias.RecusasDaProtecaoDasExigencias(configuracao, cadastros.Protecao)),
        new(static (configuracao, _) => BaseLegalDasExigencias.Recusas(configuracao)),
        new(static (configuracao, cadastros) => DatasDeReferenciaDosDados.Conferir(configuracao, cadastros)),
        new(static (configuracao, cadastros) => RegrasDasModalidadesNaInscricao.Recusas(configuracao, cadastros.DadosDeModalidade)),
        new(static (configuracao, _) => RegrasDaColeta.ColisoesDasDerivacoes(configuracao, configuracao.Coleta.RegrasDerivacao)),
        new(static (configuracao, cadastros) => PendenciasDosDados.RecusasDeDadosCitados(configuracao, cadastros.DadosDeModalidade)),
        Conferencia.Varias("formularios", static (configuracao, cadastros) => PendenciasDosFormularios.PendenciasDeDadoJaColetadoRemovido(configuracao, cadastros.Historico)),
        new(static (configuracao, cadastros) => ConferenciaDasRegrasDosFormularios.Conferir(ConhecimentoDosDados.Da(configuracao, cadastros))),
        Conferencia.Varias("formularios", static (configuracao, _) => PendenciasDosDados.PendenciasDeCampoOpcionalQueAlimentaRegra(configuracao)),
        new(static (configuracao, cadastros) => ConferenciaDaRepeticaoPorGrupo.Conferir(ConhecimentoDosDados.Da(configuracao, cadastros), RepeticaoDaExigencia.DaConfiguracao(configuracao))),
        // Uma conferência por família: a ordenação pela posição no documento vale dentro de cada uma.
        .. ConferenciaDaExigenciaDeEnvio.Recusas.Select(static recusa =>
            new Conferencia((configuracao, _) => ConferenciaDaExigenciaDeEnvio.DaFamilia(recusa, VinculoDeEnvio.DaConfiguracao(configuracao)))),
        Conferencia.Unica("formularios", static (configuracao, _) => PendenciasDosFormularios.EdicaoDoEnemSemClassificacaoEnem(configuracao.Coleta.Campos, configuracao.Identidade.OrigemCandidatos ?? default, configuracao.Avaliacao.Classificacao)),
        Conferencia.Varias("formularios", static (configuracao, _) => PendenciasDosDados.PendenciasDeDadoColetadoSemValoresOfertados(configuracao)),
        new(static (configuracao, _) => PendenciasDosDados.RecusasDeMunicipioDoFadaForaDaArea(configuracao)),
        new(static (configuracao, _) => PendenciasDosFormularios.PendenciasDaInscricao(configuracao)),
        Conferencia.Unica("formularios", static (configuracao, _) => PendenciasDosFormularios.PendenciaDaEdicaoDoEnem(configuracao)),
        Conferencia.Varias("formularios", static (configuracao, _) => PendenciasDosFormularios.PendenciasDaFaseDosFormularios(configuracao)),
        new(static (configuracao, _) => PrazosDeEnvioDosFormularios.Causas(configuracao)),
        new(static (configuracao, _) => PendenciasDosFormularios.PendenciasDaIsencao(configuracao)),
        new(static (configuracao, _) => PendenciasDosFormularios.PendenciasDasChamadas(configuracao)),
        new(static (configuracao, _) => PendenciasDosFormularios.PendenciasDaPrimeiraFaseDepoisDaImportacao(configuracao)),
        Conferencia.Varias("formularios", static (configuracao, _) => PendenciasDosFormularios.PendenciasDosItensForaDeSecao(configuracao)),
        Conferencia.Varias("formularios", static (configuracao, _) => PendenciasDosFormularios.PendenciasDosItensEmExcesso(configuracao)),
        new(static (configuracao, _) => RegrasDasModalidadesNasOfertas.RegraDeAplicabilidadeDivergenteEntreOfertas(configuracao.Vagas.DistribuicaoVagas, configuracao.Origem)),
        new(static (configuracao, _) => RegrasDasModalidadesNasOfertas.RegraIncoerenteComANatureza(configuracao.Vagas.DistribuicaoVagas, configuracao.Origem)),
        new(static (configuracao, _) => RegrasDasModalidadesNasOfertas.RemanejamentoIncoerenteComANatureza(configuracao.Vagas.DistribuicaoVagas, configuracao.Origem)),
        Conferencia.Unica("distribuicaoVagas", static (configuracao, _) => PendenciasDaDistribuicaoDeVagas.PendenciaDasCotasDaLeiEntreOfertas(configuracao)),
        new(static (configuracao, _) => ExclusividadeEntreCotaEAcaoAfirmativa.RecusasDaExclusividadeEntreCotaEAcaoAfirmativa(configuracao)),
        Conferencia.Varias("coleta", static (configuracao, _) => PendenciasDosDados.PendenciasDoGrafoConjunto(configuracao)),
        new(static (configuracao, _) => PendenciasDoDesempate.RecusasDosCriteriosDesempate(configuracao)),
    ];

    internal static IReadOnlyList<FieldError> Causas(ConfiguracaoDeclarada configuracao, CadastrosDaConfiguracao cadastros)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(cadastros);

        return
        [
            .. Conferencias.SelectMany(conferencia => OrdemDasRecusasDasExigencias.NoDocumento(conferencia.Pendencias(configuracao, cadastros), configuracao.Origem)),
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
