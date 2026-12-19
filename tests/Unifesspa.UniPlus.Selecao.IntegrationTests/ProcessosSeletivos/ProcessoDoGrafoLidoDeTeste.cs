namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Runtime.CompilerServices;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class ProcessoDoGrafoLidoDeTeste
{
    internal static ProcessoSeletivo Criar(ProcessoSeletivo origem, ConfiguracaoPublicada grafo)
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar(
            origem.Identidade.Nome!, origem.Identidade.TipoProcesso!, origem.Identidade.OrigemCandidatos!.Value,
            origem.UnidadeAdministradoraOrigemId, origem.Identidade.UnidadeAdministradora!,
            grafo.Cronograma.Localidade ?? origem.Localidade!, grafo.IdentificadorLegivel ?? origem.Identidade.IdentificadorLegivel!.Value);
        DefinirCronogramaEOferta(processo, grafo);
        DefinirClassificacao(processo, grafo);
        DefinirFormularios(processo, grafo);
        DefinirExigenciasEContagemDePrazo(processo, grafo);
        return processo;
    }

    private static void Aceita(Result resultado) =>
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);

    private static void DefinirCronogramaEOferta(ProcessoSeletivo processo, ConfiguracaoPublicada grafo)
    {
        Aceita(processo.DefinirCronogramaFases(grafo.Cronograma.CronogramaFases, [], new([])));
        Aceita(processo.DefinirEtapas(grafo.Avaliacao.Etapas, new([])));
        Aceita(processo.DefinirAtendimentoEspecializado(grafo.Vagas.AtendimentoEspecializado!));
        Aceita(processo.DefinirDistribuicaoVagas(grafo.Vagas.DistribuicaoVagas, DadosDeModalidadeDeTeste.DoCatalogo));
        if (grafo.Vagas.OpcoesDeCurso.Numero is not null)
        {
            Aceita(processo.DefinirOpcoesDeCurso(grafo.Vagas.OpcoesDeCurso));
        }
    }

    private static void DefinirClassificacao(ProcessoSeletivo processo, ConfiguracaoPublicada grafo)
    {
        Aceita(processo.DefinirClassificacao(grafo.Avaliacao.Classificacao!));
        Aceita(processo.DefinirCriteriosDesempate(grafo.Avaliacao.CriteriosDesempate));
        Aceita(processo.DefinirFada(grafo.Vagas.Fada is not null, grafo.Vagas.Fada));
        if (grafo.Vagas.Cascata is not null) Aceita(processo.DefinirCascataRemanejamento(grafo.Vagas.Cascata));
        if (grafo.Vagas.Preenchimento is { } preenchimento) DefinirPreenchimento(processo, preenchimento);
        Aceita(processo.DefinirConfiguracaoDivulgacao(grafo.DivulgacaoETaxa.ConfiguracaoDivulgacao));
        Aceita(processo.DefinirTaxaInscricao(grafo.DivulgacaoETaxa.ConfiguracaoTaxaInscricao));
        Aceita(processo.DefinirRegrasDerivacao(grafo.Coleta.RegrasDerivacao));
    }

    private static void DefinirPreenchimento(ProcessoSeletivo processo, PreenchimentoDasVagas preenchimento)
    {
        string?[] ordem = [.. preenchimento.OrdemDeOcupacao.Select(item => item.ModalidadeCodigo)];
        LinhaDeclarada?[] linhas = [.. preenchimento.Linhas.Select(linha => new LinhaDeclarada(
            linha.ModalidadeCodigo, [.. linha.Destinos.Select(destino => destino.ModalidadeCodigo)]))];
        Aceita(processo.DefinirPreenchimentoDasVagas(new(Citar(preenchimento.RegraDeOcupacao),
            Citar(preenchimento.RegraDoQuadro), preenchimento.RegraDoMomento is null ? null : Citar(preenchimento.RegraDoMomento), ordem, linhas)));
    }

    private static RegraCitada Citar(ReferenciaRegra referencia)
    {
        RegraDoCatalogoCitada regra = PreenchimentoFederalDeTeste.Regra(referencia.Codigo, referencia.Versao);
        regra.Referencia.Hash.Should().Be(referencia.Hash);
        return new(regra);
    }

    // Cada formulário entra depois dos de fase anterior, porque a regra de um formulário só cita o que um anterior já coleta.
    // A coleta de cada um é separada antes de definir qualquer formulário: ao entrar no processo, o item muda o formulário a que pertence.
    private static void DefinirFormularios(ProcessoSeletivo processo, ConfiguracaoPublicada grafo)
    {
        foreach (ColetaDoFormularioLido coleta in ColetasNaOrdemDasFases(grafo))
        {
            Aceita(processo.DefinirFormulario(coleta.Formulario.Declarado, coleta.Formulario.Titulo, [.. coleta.Formulario.Paginas], coleta.Itens, new(coleta.Formulario.ConsequenciaDaFaltaDeEnvio, coleta.Formulario.PrazoDeEnvio), FormularioDeTeste.CatalogoDeTeste));
            DefinirColeta(processo, coleta);
        }

        DefinirOpcoesDosDados(processo, grafo);
    }

    private static void DefinirOpcoesDosDados(ProcessoSeletivo processo, ConfiguracaoPublicada grafo)
    {
        foreach (OpcoesDoDado dado in grafo.Coleta.OpcoesDosDados)
        {
            // O envelope congela a mínima efetiva do ENEM; na escrita ela é fixa e não deve ser enviada.
            int? minima = dado.DadoCodigo == EdicoesDoEnem.Dado ? null : dado.QuantidadeMinimaDeEscolhas;
            bool variosValores = dado.QuantidadeMinimaDeEscolhas is not null || dado.QuantidadeMaximaDeEscolhas is not null;
            Aceita(processo.DefinirOpcoesDoDado(dado.DadoCodigo,
                [.. dado.Opcoes.Select(static opcao => new OpcaoNoDocumento(opcao.Ordem, opcao.Codigo, opcao.Rotulo))],
                minima, dado.QuantidadeMaximaDeEscolhas, new(true, variosValores, [], dado.DadoCodigo), CatalogoDeLeiautesDoInep.Padrao));
        }
    }

    // Ao entrar em um processo, o item muda o formulário a que pertence; por isso a divisão da coleta por formulário
    // é feita uma só vez por grafo, e quem monta outro processo do mesmo grafo reaproveita a divisão.
    private static readonly ConditionalWeakTable<ConfiguracaoPublicada, List<ColetaDoFormularioLido>> ColetasPorGrafo = new();

    private static List<ColetaDoFormularioLido> ColetasNaOrdemDasFases(ConfiguracaoPublicada grafo) =>
        ColetasPorGrafo.GetValue(grafo, DividirColetaPorFormulario);

    private static List<ColetaDoFormularioLido> DividirColetaPorFormulario(ConfiguracaoPublicada grafo) =>
    [
        .. grafo.Coleta.Formularios
            .OrderBy(formulario => OrdemDaFase(grafo, formulario))
            .ThenBy(static formulario => formulario.Codigo, CodigoDoFormulario.OrdemOrdinal)
            .Select(formulario => new ColetaDoFormularioLido(
                formulario,
                [.. grafo.Coleta.Itens.Where(item => item.FormularioId == formulario.Id)],
                [.. grafo.Coleta.GruposColetados.Where(grupo => grupo.FormularioId == formulario.Id)],
                [.. grafo.Coleta.TermosExigidos.Where(termo => termo.FormularioId == formulario.Id)])),
    ];

    private static int OrdemDaFase(ConfiguracaoPublicada grafo, FormularioProcesso formulario) =>
        grafo.Cronograma.CronogramaFases.FirstOrDefault(fase => fase.Id == formulario.FaseId)?.Ordem ?? int.MaxValue;

    private static void DefinirColeta(ProcessoSeletivo processo, ColetaDoFormularioLido coleta)
    {
        Aceita(processo.DefinirDadosColetados(coleta.Formulario.Codigo, coleta.Itens, FormularioDeTeste.CatalogoDeTeste, coleta.Grupos));
        Aceita(processo.DefinirTermosDoFormulario(coleta.Formulario.Codigo, coleta.Termos, FormularioDeTeste.CatalogoDeTeste));
    }

    private sealed record ColetaDoFormularioLido(
        FormularioProcesso Formulario,
        IReadOnlyList<DadoColetado> Itens,
        IReadOnlyList<GrupoColetado> Grupos,
        IReadOnlyList<TermoExigidoFormulario> Termos);

    private static void DefinirExigenciasEContagemDePrazo(ProcessoSeletivo processo, ConfiguracaoPublicada grafo)
    {
        Aceita(processo.DefinirReferenciaTemporalDados(grafo.Coleta.ReferenciaTemporalDados));
        Aceita(processo.DefinirDocumentosExigidos([.. grafo.Exigencias.RegrasDeComprovacao.Where(n => n.RegraQueContemId is null)]));
        if (grafo.Cronograma.AlgoritmoContagemPrazo is { } algoritmo)
        {
            Aceita(processo.DefinirAlgoritmoContagemPrazo(algoritmo));
        }
    }
}
