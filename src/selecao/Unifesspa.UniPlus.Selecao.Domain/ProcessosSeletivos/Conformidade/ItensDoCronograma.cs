namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConceitoDaAvaliacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os itens do painel sobre o cronograma de fases e etapas, na ordem em que a conferência da configuração confere.</summary>
internal static class ItensDoCronograma
{
    internal static IReadOnlyList<ItemConformidade> Avaliar(ConfiguracaoDeclarada configuracao, CadastrosDaConfiguracao cadastros)
    {
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do(configuracao.Cronograma.CronogramaFases, configuracao.Origem);
        EtapasDoProcesso etapas = EtapasDoProcesso.Das(configuracao.Avaliacao.Etapas, configuracao.Origem);

        return
        [
            .. DaPublicacao(configuracao, cronograma, etapas, cadastros.ContagemDePrazos),
            cronograma.ItemDaPrecedenciaEntreFases(cadastros.Precedencias),
            .. DoCicloRecursal(configuracao, cronograma, etapas, cadastros.TiposDeAtoUnicos.Nomes),
            .. DasBancasEDaJanelaDasEtapas(configuracao, cronograma, etapas, cadastros.Corretores),
            .. Competencias(configuracao, cronograma, etapas, cadastros),
            .. ConferenciaDosTiposDeAto.Itens(cronograma, etapas, cadastros.TiposDeAtoUnicos),
        ];
    }

    private static ItemConformidade[] DaPublicacao(
        ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma, EtapasDoProcesso etapas, ContextoDeContagemDePrazos contexto) =>
    [
        cronograma.ItemDaExistenciaDeFases(),
        cronograma.ItemDasDeclaracoes(),
        cronograma.ItemDasFasesEmConjunto(),
        etapas.ItemDasDeclaracoes(),
        etapas.ItemDasEtapasEmConjunto(),
        EtapasNoCronograma.ItemDaFaseQueAgrupaEtapas(cronograma, etapas),
        EtapasNoCronograma.ItemDaFaseDeclaradaPelaEtapa(cronograma, etapas),
        cronograma.ItemDaInscricaoPropria(configuracao.Identidade.OrigemCandidatos),
        .. ExigenciaDaHomologacaoPorOrigem.Itens(configuracao.Identidade.OrigemCandidatos, cronograma, etapas),
        PrecedenciaDaImportacaoDoInep.Conferir(cronograma, etapas, configuracao.Coleta.OpcoesDeclaradas).NoItem("cronograma_importacao_do_inep_antes_da_homologacao", DimensaoConformidade.Cronograma, "Cronograma: a fase que importa as notas do ENEM termina antes da fase que homologa as inscrições"),
        .. cronograma.ItensDaCompletude(contexto.FusoInstitucional),
        cronograma.ItemDasVagasOfertadas(configuracao.Vagas.HaVagasOfertadas),
    ];

    private static ItemConformidade[] DoCicloRecursal(
        ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma, EtapasDoProcesso etapas, NomesDosTiposDeAto nomes) =>
    [
        CicloRecursalDoProcesso.Item(cronograma, etapas, nomes),
        cronograma.ItemDaAncoraDoRecurso(),
        etapas.ItemDaAncoraDoRecurso(),
        cronograma.ItemDosCandidatosAtendidos(),
        ItemDosProcedimentos(configuracao),
        ItemDosFormularios(configuracao, cronograma),
        ItemDoEfeitoSuspensivo(configuracao),
    ];

    private static ItemConformidade ItemDosProcedimentos(ConfiguracaoDeclarada configuracao)
    {
        IReadOnlyList<FaseOuEtapaCitada> partes = PendenciasDosProcedimentosDeRecurso.FasesEEtapasQueImpedemConferirProcedimentos(configuracao);
        return Item("cronograma_procedimento_de_recurso", FaseOuEtapaCitada.ComParteRecusada(
            "Cronograma: cada recurso tem procedimento de revisão para as decisões da fase ou etapa", partes),
            PendenciasDosProcedimentosDeRecurso.CausasDosProcedimentosDeRecurso(configuracao).Count == 0 && partes.Count == 0);
    }

    private static ItemConformidade ItemDosFormularios(ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma)
    {
        IReadOnlyList<FaseOuEtapaCitada> partes = FormulariosDosRecursos.FasesEEtapasQueImpedemConferirFormularios(configuracao);
        return Item("cronograma_formulario_do_recurso", FaseOuEtapaCitada.ComParteRecusada(
            "Cronograma: cada recurso indica formulário adequado", partes),
            FormulariosDosRecursos.Causas(configuracao, cronograma).Count == 0 && partes.Count == 0
                && !configuracao.Origem.TemParteRecusadaEm("formularios")
                && !FormulariosDosRecursos.AlgumCitaFormularioNaoLido(configuracao));
    }

    private static ItemConformidade ItemDoEfeitoSuspensivo(ConfiguracaoDeclarada configuracao)
    {
        IReadOnlyList<FaseOuEtapaCitada> partes = PendenciasDosProcedimentosDeRecurso.FasesEEtapasQueImpedemConferirProcedimentos(configuracao);
        return Item("cronograma_efeito_suspensivo_aceito", FaseOuEtapaCitada.ComParteRecusada(
            "Cronograma: nenhum recurso declara efeito suspensivo, que o sistema ainda não aceita", partes),
            EfeitoSuspensivoAindaNaoAceito.Causas(configuracao).Count == 0 && partes.Count == 0);
    }

    private static ItemConformidade[] DasBancasEDaJanelaDasEtapas(
        ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma, EtapasDoProcesso etapas, CorretoresDasEtapas corretores) =>
    [
        .. ConferenciaDasBancas.Itens(configuracao.Identidade.OrigemCandidatos, cronograma, etapas, corretores,
            configuracao.Cronograma.ConferenciasDasBancas, configuracao.Avaliacao.ConferenciasDasBancas),
        Veredicto.Com(PendenciasDaCorrecaoIndependente.CausasDaCorrecaoIndependente(configuracao, corretores), etapas.EtapasRecusadasPelaLeitura)
            .NoItem("etapa_correcao_independente_com_dois_corretores", DimensaoConformidade.Etapas, "Etapa de tipo que exige correção independente com regra de consolidação de ao menos dois corretores distintos"),
        EtapasNoCronograma.ItemDaJanelaDaEtapaNaFase(cronograma, etapas),
    ];

    private static IEnumerable<ItemConformidade> Competencias(ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma,
        EtapasDoProcesso etapas, CadastrosDaConfiguracao cadastros) =>
        PonteiroNoDocumento.Converter(ConferenciaDasCompetenciasDasBancas.Conferir(cronograma, etapas,
            Completar(configuracao.Cronograma.ConferenciasDasBancas, cronograma.Fases.SelectMany(static fase => fase.Bancas.Declaradas)),
            Completar(configuracao.Avaliacao.ConferenciasDasBancas, etapas.Etapas.SelectMany(static etapa => etapa.Bancas.Declaradas)),
            configuracao.Vagas.ModalidadesOferecidas, ConhecimentoDosDados.Da(configuracao, cadastros), cadastros.DadosDoCandidato), configuracao.Origem)
            .Select(static causa => ItemConformidade.DaCausa(causa, DimensaoConformidade.Cronograma));

    private static ConferenciasDasBancasPorChave Completar(ConferenciasDasBancasPorChave indice, IEnumerable<BancaDeclarada> bancas) =>
        new(bancas.Select(banca => indice.Buscar(banca.Chave) ?? new ConferenciaDaBancaDeclarada(banca.Chave, null, [])));

    private static ItemConformidade Item(string codigo, string mensagem, bool conforme) =>
        new(codigo, DimensaoConformidade.Cronograma, mensagem, conforme);
}
