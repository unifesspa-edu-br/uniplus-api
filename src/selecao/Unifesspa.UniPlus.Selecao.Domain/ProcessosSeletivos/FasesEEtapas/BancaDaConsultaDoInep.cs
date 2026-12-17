namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class BancaDaConsultaDoInep
{
    internal enum SituacaoDaBanca { Resolvida, Ambigua, SemBanca, SoNasEtapas }

    internal readonly record struct ResultadoDaBanca(SituacaoDaBanca Situacao, ChaveLocal? Chave);

    internal static ResultadoDaBanca Resolver(FaseDeclarada fase, EtapasDoProcesso etapas)
    {
        ChaveLocal[] elegiveis = [.. ExigenciaDasBancasDaHomologacao.BancasDeHomologacaoDasInscricoes(fase, etapas)
            .Select(static banca => banca.Chave).Distinct()];
        if (elegiveis.Length == 0) return new(SituacaoDaBanca.SemBanca, null);
        if (elegiveis.Length == 1) return new(SituacaoDaBanca.Resolvida, elegiveis[0]);
        if (!fase.Bancas.Declaradas.Any(static banca => banca.Tipo.AvaliaODecisao(TipoMotivoDeDecisao.HomologacaoDasInscricoes)))
            return new(SituacaoDaBanca.SoNasEtapas, null);
        string? resultado = fase.Atos.RegraDeHomologacao?.ResultadoAtoCodigo;
        ChaveLocal[] escolhidas = [.. fase.Atos.BancasIndicadasNoProduto(resultado, elegiveis)];
        return escolhidas.Length == 1 ? new(SituacaoDaBanca.Resolvida, escolhidas[0]) : new(SituacaoDaBanca.Ambigua, null);
    }

    internal static Veredicto Conferir(OrigemCandidatos? origem, CronogramaDoProcesso cronograma, EtapasDoProcesso etapas)
    {
        if (origem is null) return Veredicto.SemJulgar;
        FaseOuEtapaCitada[] partes = [.. cronograma.FasesRecusadasPelaLeitura, .. cronograma.Fases.SelectMany(fase => PartesRecusadas(fase, etapas))];
        return Veredicto.Com([.. CausasDaBancaAmbigua(cronograma, etapas), .. CausasDaEdicaoEmMaisDeUmaFase(cronograma)], partes);
    }

    private static IEnumerable<FieldError> CausasDaBancaAmbigua(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas) =>
        cronograma.Fases.Select((fase, posicao) => (fase, posicao))
            .Where(par => PartesRecusadas(par.fase, etapas).Length == 0 && ExigeConsultaAoInep(par.fase))
            .Where(par => Resolver(par.fase, etapas).Situacao == SituacaoDaBanca.Ambigua)
            .Select(static par => CausaDaBancaAmbigua(par.fase, par.posicao));

    /// <summary>
    /// Cada edição do exame é consultada ao INEP por uma só fase: com duas fases na mesma edição, a banca que gera o envio e recebe o
    /// retorno não se distingue. A causa fica na condição da fase que repete a edição, e a fase que a consultou primeiro é a citada.
    /// A fase cuja regra de homologação ou cujos produtos a leitura recusou não se confere: não se sabe se ela consulta o INEP.
    /// </summary>
    private static IEnumerable<FieldError> CausasDaEdicaoEmMaisDeUmaFase(CronogramaDoProcesso cronograma)
    {
        ConsultaDaFase[] consultas = [.. cronograma.Fases.Select(static (fase, posicao) => (Fase: fase, Posicao: posicao))
            .Where(static par => !RegraOuProdutosRecusados(par.Fase))
            .SelectMany(static par => ConfirmacoesDaFase(par.Fase).DistinctBy(static confirmacao => confirmacao.Condicao.EdicaoDoExame)
                .Select(confirmacao => new ConsultaDaFase(par.Fase, par.Posicao, confirmacao)))];
        return consultas
            .Select(consulta => (Consulta: consulta, Primeira: consultas.First(outra => outra.Confirmacao.Condicao.EdicaoDoExame == consulta.Confirmacao.Condicao.EdicaoDoExame)))
            .Where(static par => par.Primeira.Posicao != par.Consulta.Posicao)
            .Select(static par => CausaDaEdicaoEmMaisDeUmaFase(par.Consulta, par.Primeira.Fase));
    }

    private sealed record ConsultaDaFase(FaseDeclarada Fase, int Posicao, (CondicaoDeHomologacao Condicao, int Alternativa, int Posicao) Confirmacao);

    /// <summary>Se a fase publica o resultado da homologação com a confirmação do INEP, de qualquer edição do exame.</summary>
    internal static bool ExigeConsultaAoInep(FaseDeclarada fase) => RegraQueConsultaOInep(fase)?.TemConfirmacaoDoInep == true;

    /// <summary>Se a fase publica o resultado da homologação com a confirmação do INEP da edição do exame dada.</summary>
    internal static bool ExigeConsultaAoInepNaEdicao(FaseDeclarada fase, int edicaoDoExame) =>
        RegraQueConsultaOInep(fase)?.ConfirmaOInepNaEdicao(edicaoDoExame) == true;

    private static RegraDeHomologacaoDasInscricoes? RegraQueConsultaOInep(FaseDeclarada fase) =>
        fase.Atos.RegraDeHomologacao is { ResultadoAtoCodigo: { } resultado } regra && fase.Atos.PublicaComPapel(resultado) ? regra : null;

    private static IEnumerable<(CondicaoDeHomologacao Condicao, int Alternativa, int Posicao)> ConfirmacoesDaFase(FaseDeclarada fase) =>
        RegraQueConsultaOInep(fase)?.CondicoesDoInep() ?? [];

    private static bool RegraOuProdutosRecusados(FaseDeclarada fase) =>
        fase.ParteRecusadaEm(FaseDeclarada.CampoDaRegraDeHomologacao) || fase.ParteRecusadaEm(FaseDeclarada.ListaDosProdutos);

    private static FaseOuEtapaCitada[] PartesRecusadas(FaseDeclarada fase, EtapasDoProcesso etapas) =>
    [
        .. RegraOuProdutosRecusados(fase) ? new[] { fase.Citada } : [],
        .. ExigenciaDasBancasDaHomologacao.BancasDaFaseRecusadas(fase, etapas),
    ];

    private static FieldError CausaDaBancaAmbigua(FaseDeclarada fase, int posicao) => CronogramaDoProcesso.NaFase(posicao, FaseDeclarada.ListaDosProdutos,
        new DomainError(ProcessoSeletivoErrorCodes.BancaDaConsultaDoInepAmbigua,
            $"A fase {fase.Citacao} homologa as inscrições com a confirmação do INEP e tem mais de uma banca de homologação das inscrições, nela ou nas etapas dela. O resultado da homologação não indica uma só dessas bancas para consultar o INEP. A banca indicada no resultado é quem gera o envio e publica o resultado. Indique, no resultado da fase, a banca da fase que consulta o INEP."));

    private static FieldError CausaDaEdicaoEmMaisDeUmaFase(ConsultaDaFase consulta, FaseDeclarada primeira) => CronogramaDoProcesso.NaFase(
        consulta.Posicao, EdicoesDoExameDaHomologacao.CaminhoDaEdicao(consulta.Confirmacao.Alternativa, consulta.Confirmacao.Posicao),
        new DomainError(ProcessoSeletivoErrorCodes.EdicaoDoExameConsultadaEmMaisDeUmaFase,
            $"A edição {consulta.Confirmacao.Condicao.EdicaoDoExame} do exame é consultada ao INEP pela fase {consulta.Fase.Citacao} e também pela fase {primeira.Citacao}. Cada edição é consultada por uma só fase, que gera o envio e recebe o retorno. Deixe só uma das duas fases confirmando o resultado no INEP para essa edição."));
}
