namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que retificar os períodos faz: cada fase e cada etapa que continua no processo, achada pela chave, recebe o início e o
/// fim novos, mantendo o <c>Id</c>; exigências e regras acompanham a mudança planejada. O plano guarda as próprias partes do processo, que a
/// <see cref="ConfiguracaoDeclarada"/> entrega sem copiá-las, e é calculado antes de qualquer efeito.
/// </summary>
internal sealed record PlanoAplicadoDaRetificacao(
    IReadOnlyList<(FaseCronograma Fase, PeriodosRetificados.Periodo Periodo)> Fases,
    IReadOnlyList<(EtapaProcesso Etapa, PeriodosRetificados.Periodo Periodo)> Etapas, MudancaDaConfiguracao Mudanca, ConfiguracaoDeclarada Declaracao, BancasIncluidasLidas? BancasIncluidas, BancasMantidasLidas? BancasMantidas = null, BancasResponsaveisDosProdutosLidas? BancasResponsaveisDosProdutos = null,
    IReadOnlyList<(FormularioProcesso Formulario, bool Obrigatorio)>? ObrigatoriedadesDosFormularios = null,
    IReadOnlyList<(FormularioProcesso Formulario, bool? Permite)>? OpcoesDeEnvioDosFormularios = null) : IPlanoDaEdicao
{
    /// <summary>
    /// Acha cada parte pela chave. A chave que o processo não tem é defeito de quem pediu: o corte da retificação só deixa
    /// passar parte que o processo publicado já tem.
    /// </summary>
    /// <exception cref="InvalidOperationException">Uma chave não é de nenhuma fase ou etapa do processo.</exception>
    internal static Result<PlanoAplicadoDaRetificacao> Planejar(ConfiguracaoDeclarada declaracao, PeriodosRetificados periodos, MudancaDaConfiguracao mudanca, BancasIncluidasLidas? bancasIncluidas, BancasMantidasLidas? bancasMantidas = null, BancasResponsaveisDosProdutosLidas? bancasResponsaveisDosProdutos = null,
        FormulariosDaRetificacao? formularios = null) =>
        Result<PlanoAplicadoDaRetificacao>.Success(new PlanoAplicadoDaRetificacao(
            [.. periodos.Fases.Select(periodo => (Achar(declaracao.Cronograma.CronogramaFases, static fase => fase.Chave, periodo), periodo))],
            [.. periodos.Etapas.Select(periodo => (Achar(declaracao.Avaliacao.Etapas, static etapa => etapa.Chave, periodo), periodo))], mudanca, declaracao, bancasIncluidas, bancasMantidas, bancasResponsaveisDosProdutos,
            [.. declaracao.Coleta.Formularios.Where(f => formularios?.Obrigatoriedades.ContainsKey(f.Codigo.Valor) == true)
                .Select(f => (f, formularios!.Obrigatoriedades[f.Codigo.Valor]))],
            [.. declaracao.Coleta.Formularios.Where(f => formularios?.OpcoesDeEnvio?.ContainsKey(f.Codigo.Valor) == true)
                .Select(f => (f, formularios!.OpcoesDeEnvio![f.Codigo.Valor]))]));

    internal IReadOnlyList<BancaRetirada> BancasRetiradas { get; init; } = [];

    public void AtualizarPartes()
    {
        RetirarBancas();
        IncluirBancas();
        RetificarBancasResponsaveisDosProdutos();
        RetificarRegrasDasBancas();
        RetificarImpedimentosDasBancas();
        RetificarPeriodos();
        RetificarObrigatoriedades();
        RetificarOpcoesDeEnvio();
    }

    private void RetificarObrigatoriedades()
    {
        foreach ((FormularioProcesso formulario, bool obrigatorio) in ObrigatoriedadesDosFormularios ?? [])
            formulario.RetificarObrigatoriedade(obrigatorio);
    }

    private void RetificarOpcoesDeEnvio()
    {
        foreach ((FormularioProcesso formulario, bool? permite) in OpcoesDeEnvioDosFormularios ?? [])
            formulario.DeclararEnvioComOCadastroEmAnalise(permite);
    }

    private void RetificarPeriodos()
    {
        foreach ((FaseCronograma fase, PeriodosRetificados.Periodo periodo) in Fases)
        {
            fase.RetificarPeriodo(periodo.Inicio, periodo.Fim);
            if (periodo.IncluiPreAnalise) fase.RetificarPreAnalise(periodo.EtapaDePreAnaliseChave);
        }

        foreach ((EtapaProcesso etapa, PeriodosRetificados.Periodo periodo) in Etapas)
        {
            etapa.RetificarPeriodo(periodo.Inicio, periodo.Fim);
        }
    }

    private void RetificarBancasResponsaveisDosProdutos()
    {
        if (BancasResponsaveisDosProdutos is null) return;
        foreach (BancaResponsavelLidaDoProduto banca in BancasResponsaveisDosProdutos.Itens)
        {
            if (banca.NaEtapa)
                Retificar(Declaracao.Avaliacao.Etapas.SingleOrDefault(etapa => etapa.Chave.Valor == banca.ChaveDoLugar)?.Produtos, banca);
            else
                Retificar(Declaracao.Cronograma.CronogramaFases.SingleOrDefault(fase => fase.Chave.Valor == banca.ChaveDoLugar)?.Produtos, banca);
        }
    }

    private static void Retificar<T>(IEnumerable<T>? produtos, BancaResponsavelLidaDoProduto banca) where T : IProdutoPublicado =>
        produtos?.SingleOrDefault(produto => produto.AtoCodigo == banca.AtoCodigo && produto.Papel == banca.Papel)?.AtualizarBanca(banca.BancaResponsavelChave);

    private void RetificarImpedimentosDasBancas()
    {
        if (BancasMantidas is null) return;
        foreach (ImpedimentoLidoDaBanca impedimento in BancasMantidas.Impedimentos)
        {
            if (impedimento.NaEtapa)
                AcharBancaDaEtapa(impedimento.ChaveDoLugar, impedimento.Banca)?.DeclararImpedimentoDeQuemAvaliou(impedimento.ImpedeQuemAvaliouDeJulgarORecurso);
            else
                AcharBancaDaFase(impedimento.ChaveDoLugar, impedimento.Banca)?.DeclararImpedimentoDeQuemAvaliou(impedimento.ImpedeQuemAvaliouDeJulgarORecurso);
        }
    }

    private BancaRequerida? AcharBancaDaFase(string chaveDoLugar, ChaveLocal banca) =>
        Declaracao.Cronograma.CronogramaFases.SingleOrDefault(fase => fase.Chave.Valor == chaveDoLugar)?
            .BancasRequeridas.SingleOrDefault(existente => existente.Chave == banca);

    private BancaDaEtapa? AcharBancaDaEtapa(string chaveDoLugar, ChaveLocal banca) =>
        Declaracao.Avaliacao.Etapas.SingleOrDefault(etapa => etapa.Chave.Valor == chaveDoLugar)?
            .Bancas.SingleOrDefault(existente => existente.Chave == banca);

    private void RetificarRegrasDasBancas()
    {
        if (BancasMantidas is null) return;
        foreach ((string chaveDoLugar, IReadOnlyList<RegraLidaDaBanca> regras) in BancasMantidas.DasFases)
            foreach (RegraLidaDaBanca regra in regras)
                AcharBancaDaFase(chaveDoLugar, regra.Banca)?.RetificarRegraDeDeliberacao(regra.Regra);
        foreach ((string chaveDoLugar, IReadOnlyList<RegraLidaDaBanca> regras) in BancasMantidas.DasEtapas)
            foreach (RegraLidaDaBanca regra in regras)
                AcharBancaDaEtapa(chaveDoLugar, regra.Banca)?.RetificarRegraDeDeliberacao(regra.Regra);
    }

    private void RetirarBancas()
    {
        foreach (FaseCronograma fase in Declaracao.Cronograma.CronogramaFases.Where(fase => BancasRetiradas.Any(banca => !banca.NaEtapa && banca.ChaveDoLugar == fase.Chave.Valor)))
            fase.RetirarBancas([.. BancasRetiradas.Where(banca => !banca.NaEtapa && banca.ChaveDoLugar == fase.Chave.Valor).Select(static banca => banca.Banca)]);
        foreach (EtapaProcesso etapa in Declaracao.Avaliacao.Etapas.Where(etapa => BancasRetiradas.Any(banca => banca.NaEtapa && banca.ChaveDoLugar == etapa.Chave.Valor)))
            etapa.RetirarBancas([.. BancasRetiradas.Where(banca => banca.NaEtapa && banca.ChaveDoLugar == etapa.Chave.Valor).Select(static banca => banca.Banca)]);
    }

    private void IncluirBancas()
    {
        if (BancasIncluidas is null) return;
        foreach (FaseCronograma fase in Declaracao.Cronograma.CronogramaFases.Where(fase => BancasIncluidas.DasFases.ContainsKey(fase.Chave.Valor)))
            fase.IncluirBancas([.. BancasIncluidas.DasFases[fase.Chave.Valor].Select(static banca => banca.Item)]);
        foreach (EtapaProcesso etapa in Declaracao.Avaliacao.Etapas.Where(etapa => BancasIncluidas.DasEtapas.ContainsKey(etapa.Chave.Valor)))
            etapa.IncluirBancas([.. BancasIncluidas.DasEtapas[etapa.Chave.Valor].Select(static banca => banca.Item)]);
    }

    private static T Achar<T>(IEnumerable<T> partes, Func<T, ChaveLocal> chaveDe, PeriodosRetificados.Periodo periodo) =>
        partes.SingleOrDefault(parte => string.Equals(chaveDe(parte).Valor, periodo.Chave, StringComparison.Ordinal))
        ?? throw new InvalidOperationException(
            $"A chave '{periodo.Chave}' não é de nenhuma parte do processo, e o corte da retificação só aceita partes que ele já tem.");
}
