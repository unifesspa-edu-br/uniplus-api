namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Monta os blocos da configuração a partir dos valores conferidos do envelope.</summary>
internal static class ConfiguracaoPublicadaDoEnvelope
{
    internal static ConfiguracaoPublicada Montar(BlocosDoEnvelope blocos, IReadOnlyList<RegraDeComprovacao> regras,
        IReadOnlyList<DadoColetado> campos, IReadOnlyList<OpcaoDoDado> opcoes) => new(
        Cronograma(blocos), Avaliacao(blocos), Vagas(blocos), Exigencias(blocos, regras), Coleta(blocos, campos, opcoes),
        DivulgacaoETaxa(blocos), blocos.Publicacao.IdentificadorLegivel)
        {
            Nome = blocos.Configuracao.Nome,
            RegraDoNomeAbreviado = blocos.Publicacao.RegraDoNomeAbreviado,
            DatasDeReferenciaDosDados = blocos.Documentos.DatasDeReferenciaDosDados,
            DonosDosDadosCalculados = blocos.Documentos.DonosDosDadosCalculados,
            MotivosDeDecisao = blocos.Configuracao.MotivosDeDecisao,
            ProvaPresencial = blocos.Configuracao.ProvaPresencial,
            ImportacaoDoResultado = blocos.Configuracao.ImportacaoDoResultado,
            CadastroDeReserva = blocos.Configuracao.CadastroDeReserva,
            ManifestacaoDeInteresse = blocos.Configuracao.ManifestacaoDeInteresse,
            TipoDeAtoDeReferenciaDaAnalise = blocos.Publicacao.TipoDeAtoDeReferenciaDaAnalise,
        };

    private static CronogramaDeclarado Cronograma(BlocosDoEnvelope blocos) => new(
        blocos.Publicacao.Localidade!, blocos.Publicacao.AlgoritmoContagemPrazo, blocos.Configuracao.CronogramaFases,
        new(blocos.Configuracao.ConferenciasDasFases));

    private static AvaliacaoDeclarada Avaliacao(BlocosDoEnvelope blocos) => new(
        blocos.Configuracao.Etapas, blocos.Configuracao.Desempate, blocos.Configuracao.Classificacao,
        new(blocos.Configuracao.ConferenciasDasEtapas));

    private static VagasDeclaradas Vagas(BlocosDoEnvelope blocos) => new(
        blocos.Configuracao.Distribuicao, blocos.Publicacao.OpcoesDeCurso,
        // A presença do FADA é o que o envelope conserva; a declaração negativa não tem bloco próprio.
        blocos.Configuracao.Fada is not null, blocos.Configuracao.Fada, blocos.Configuracao.Cascata, blocos.Configuracao.Atendimento, blocos.Configuracao.Preenchimento);

    private static ExigenciasDeclaradas Exigencias(BlocosDoEnvelope blocos, IReadOnlyList<RegraDeComprovacao> regras) => new(
        blocos.Documentos.DocumentosExigidos, regras);

    private static ColetaDeclarada Coleta(BlocosDoEnvelope blocos, IReadOnlyList<DadoColetado> campos, IReadOnlyList<OpcaoDoDado> opcoes) => ColetaDeclarada.ComOpcoesDosDados(
        blocos.Coleta.OpcoesDosDados,
        campos, blocos.Coleta.GruposColetados, blocos.Documentos.Formularios, blocos.Documentos.TermosExigidos,
        blocos.Coleta.RegrasDerivacao, blocos.Documentos.ReferenciaTemporalDados);

    private static DivulgacaoETaxaDeclaradas DivulgacaoETaxa(BlocosDoEnvelope blocos) => new(
        blocos.Publicacao.Divulgacao, blocos.Publicacao.TaxaInscricao);
}
