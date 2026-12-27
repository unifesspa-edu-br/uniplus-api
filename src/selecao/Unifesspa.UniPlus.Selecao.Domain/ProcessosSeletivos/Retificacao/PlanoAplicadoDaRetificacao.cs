namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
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
    IReadOnlyList<(EtapaProcesso Etapa, PeriodosRetificados.Periodo Periodo)> Etapas, MudancaDaConfiguracao Mudanca, ConfiguracaoDeclarada Declaracao, PlanoDaRetificacao Plano,
    IReadOnlyList<(FormularioProcesso Formulario, bool Obrigatorio)>? ObrigatoriedadesDosFormularios = null,
    IReadOnlyList<(FormularioProcesso Formulario, bool? Permite)>? OpcoesDeEnvioDosFormularios = null) : IPlanoDaEdicao
{
    /// <summary>
    /// Acha cada parte pela chave. A chave que o processo não tem é defeito de quem pediu: o corte da retificação só deixa
    /// passar parte que o processo publicado já tem.
    /// </summary>
    /// <exception cref="InvalidOperationException">Uma chave não é de nenhuma fase ou etapa do processo.</exception>
    internal static Result<PlanoAplicadoDaRetificacao> Planejar(ConfiguracaoDeclarada declaracao, MudancaDaConfiguracao mudanca, PlanoDaRetificacao plano) =>
        Result<PlanoAplicadoDaRetificacao>.Success(new PlanoAplicadoDaRetificacao(
            [.. plano.Periodos.Fases.Select(periodo => (Achar(declaracao.Cronograma.CronogramaFases, static fase => fase.Chave, periodo), periodo))],
            [.. plano.Periodos.Etapas.Select(periodo => (Achar(declaracao.Avaliacao.Etapas, static etapa => etapa.Chave, periodo), periodo))], mudanca, declaracao, plano,
            [.. declaracao.Coleta.Formularios.Where(f => plano.Formularios?.Obrigatoriedades.ContainsKey(f.Codigo.Valor) == true)
                .Select(f => (f, plano.Formularios!.Obrigatoriedades[f.Codigo.Valor]))],
            [.. declaracao.Coleta.Formularios.Where(f => plano.Formularios?.OpcoesDeEnvio?.ContainsKey(f.Codigo.Valor) == true)
                .Select(f => (f, plano.Formularios!.OpcoesDeEnvio![f.Codigo.Valor]))]));

    public void AtualizarPartes()
    {
        RetirarBancas();
        IncluirBancas();
        RetificarBancasResponsaveisDosProdutos();
        RetificarAssinantesDasFases();
        RetificarRegrasDasBancas();
        RetificarImpedimentosDasBancas();
        RetificarRecursosDasBancas();
        RetificarPeriodos();
        RetificarOrdensDasFases();
        RetificarFasesDasEtapas();
        RetificarUnidadesDasBancas();
        RetificarObrigatoriedades();
        RetificarOpcoesDeEnvio();
    }

    private void RetificarOrdensDasFases()
    {
        if (Plano.Inclusoes is not { } inclusoes) return;
        foreach (FaseCronograma fase in Declaracao.Cronograma.CronogramaFases.Where(fase => inclusoes.OrdensDasFasesMantidas.ContainsKey(fase.Id)))
            fase.RetificarOrdem(inclusoes.OrdensDasFasesMantidas[fase.Id]);
    }

    private void RetificarFasesDasEtapas()
    {
        if (Plano.Inclusoes is not { } inclusoes) return;
        foreach (EtapaProcesso etapa in Declaracao.Avaliacao.Etapas.Where(etapa => inclusoes.FasesDasEtapasMantidas.ContainsKey(etapa.Id)))
            etapa.LigarAFase(inclusoes.FasesDasEtapasMantidas[etapa.Id]);
    }

    private void RetificarUnidadesDasBancas()
    {
        if (Plano.Inclusoes is not { } inclusoes) return;
        foreach (EtapaProcesso etapa in Declaracao.Avaliacao.Etapas.Where(etapa => inclusoes.UnidadesDasBancasMantidas.ContainsKey(etapa.Id)))
            etapa.DefinirUnidadeDasBancas(inclusoes.UnidadesDasBancasMantidas[etapa.Id]);
    }

    private void RetificarAssinantesDasFases()
    {
        foreach (AssinantesLidosDaFase item in Plano.AssinantesDasFases?.Itens ?? [])
            Declaracao.Cronograma.CronogramaFases.SingleOrDefault(fase => fase.Chave.Valor == item.ChaveDaFase)?.DefinirAssinantes(item.Codigos);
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
        if (Plano.BancasResponsaveisDosProdutos is null) return;
        foreach (BancaResponsavelLidaDoProduto banca in Plano.BancasResponsaveisDosProdutos.Itens)
        {
            if (banca.Lugar == LugarDaBanca.Etapa)
                Retificar(Declaracao.Avaliacao.Etapas.SingleOrDefault(etapa => etapa.Chave.Valor == banca.ChaveDoLugar)?.Produtos, banca);
            else
                Retificar(Declaracao.Cronograma.CronogramaFases.SingleOrDefault(fase => fase.Chave.Valor == banca.ChaveDoLugar)?.Produtos, banca);
        }
    }

    private static void Retificar<T>(IEnumerable<T>? produtos, BancaResponsavelLidaDoProduto banca) where T : IProdutoPublicado =>
        produtos?.SingleOrDefault(produto => produto.AtoCodigo == banca.AtoCodigo && produto.Papel == banca.Papel)?.AtualizarBanca(banca.BancaResponsavelChave);

    private void RetificarImpedimentosDasBancas()
    {
        if (Plano.BancasMantidas is null) return;
        foreach (ImpedimentoLidoDaBanca impedimento in Plano.BancasMantidas.Impedimentos)
        {
            if (impedimento.Lugar == LugarDaBanca.Etapa)
                AcharBancaDaEtapa(impedimento.ChaveDoLugar, impedimento.Banca)?.DeclararImpedimentoDeQuemAvaliou(impedimento.ImpedeQuemAvaliouDeJulgarORecurso);
            else
                AcharBancaDaFase(impedimento.ChaveDoLugar, impedimento.Banca)?.DeclararImpedimentoDeQuemAvaliou(impedimento.ImpedeQuemAvaliouDeJulgarORecurso);
        }
    }

    private BancaRequerida? AcharBancaDaFase(string chaveDoLugar, ChaveLocal banca) =>
        Declaracao.Cronograma.CronogramaFases.SingleOrDefault(fase => fase.Chave.Valor == chaveDoLugar)?
            .BancasRequeridas.SingleOrDefault(existente => existente.Chave == banca);

    private void RetificarRecursosDasBancas()
    {
        foreach (RecursoLidoDaBanca recurso in Plano.BancasMantidas?.Recursos ?? [])
        {
            if (recurso.Lugar == LugarDaBanca.Etapa) RetificarDeclaracoesDaBancaDaEtapa(recurso);
            else RetificarDeclaracoesDaBancaDaFase(recurso);
        }
    }

    private void RetificarDeclaracoesDaBancaDaEtapa(RecursoLidoDaBanca recurso)
    {
        if (AcharBancaDaEtapa(recurso.ChaveDoLugar, recurso.Banca) is not { } banca) return;
        banca.DeclararDistribuicaoDosCadastros(banca.Distribuicao.ComCriterioDeAtribuicaoDoRecurso(recurso.Criterio));
        banca.DeclararRedesignacao(recurso.RedesignarAnalise, recurso.RedesignarRecurso);
        banca.DeclararBancaQueJulgaORecurso(recurso.Julgamento);
    }

    private void RetificarDeclaracoesDaBancaDaFase(RecursoLidoDaBanca recurso)
    {
        if (AcharBancaDaFase(recurso.ChaveDoLugar, recurso.Banca) is not { } banca) return;
        banca.DeclararDistribuicaoDosCadastros(banca.Distribuicao.ComCriterioDeAtribuicaoDoRecurso(recurso.Criterio));
        banca.DeclararRedesignacao(recurso.RedesignarAnalise, recurso.RedesignarRecurso);
        banca.DeclararBancaQueJulgaORecurso(recurso.Julgamento);
    }

    private BancaDaEtapa? AcharBancaDaEtapa(string chaveDoLugar, ChaveLocal banca) =>
        Declaracao.Avaliacao.Etapas.SingleOrDefault(etapa => etapa.Chave.Valor == chaveDoLugar)?
            .Bancas.SingleOrDefault(existente => existente.Chave == banca);

    private void RetificarRegrasDasBancas()
    {
        if (Plano.BancasMantidas is null) return;
        foreach ((string chaveDoLugar, IReadOnlyList<RegraLidaDaBanca> regras) in Plano.BancasMantidas.DasFases)
            foreach (RegraLidaDaBanca regra in regras)
                AcharBancaDaFase(chaveDoLugar, regra.Banca)?.RetificarRegraDeDeliberacao(regra.Regra);
        foreach ((string chaveDoLugar, IReadOnlyList<RegraLidaDaBanca> regras) in Plano.BancasMantidas.DasEtapas)
            foreach (RegraLidaDaBanca regra in regras)
                AcharBancaDaEtapa(chaveDoLugar, regra.Banca)?.RetificarRegraDeDeliberacao(regra.Regra);
    }

    private void RetirarBancas()
    {
        ILookup<(LugarDaBanca Lugar, string ChaveDoLugar), ChaveLocal> porLugar = Plano.BancasRetiradas
            .ToLookup(static banca => (banca.Lugar, banca.ChaveDoLugar), static banca => banca.Banca);
        foreach (FaseCronograma fase in Declaracao.Cronograma.CronogramaFases.Where(fase => porLugar.Contains((LugarDaBanca.Fase, fase.Chave.Valor)) && !Mudanca.CronogramaFases.Saem.Contains(fase)))
            fase.RetirarBancas([.. porLugar[(LugarDaBanca.Fase, fase.Chave.Valor)]]);
        foreach (EtapaProcesso etapa in Declaracao.Avaliacao.Etapas.Where(etapa => porLugar.Contains((LugarDaBanca.Etapa, etapa.Chave.Valor)) && !Mudanca.Etapas.Saem.Contains(etapa)))
            etapa.RetirarBancas([.. porLugar[(LugarDaBanca.Etapa, etapa.Chave.Valor)]]);
    }

    private void IncluirBancas()
    {
        if (Plano.Inclusoes?.BancasIncluidas is null) return;
        foreach (FaseCronograma fase in Declaracao.Cronograma.CronogramaFases.Where(fase => Plano.Inclusoes.BancasIncluidas.DasFases.ContainsKey(fase.Chave.Valor)))
            fase.IncluirBancas([.. Plano.Inclusoes.BancasIncluidas.DasFases[fase.Chave.Valor].Select(static banca => banca.Item)]);
        foreach (EtapaProcesso etapa in Declaracao.Avaliacao.Etapas.Where(etapa => Plano.Inclusoes.BancasIncluidas.DasEtapas.ContainsKey(etapa.Chave.Valor)))
            etapa.IncluirBancas([.. Plano.Inclusoes.BancasIncluidas.DasEtapas[etapa.Chave.Valor].Select(static banca => banca.Item)]);
    }

    private static T Achar<T>(IEnumerable<T> partes, Func<T, ChaveLocal> chaveDe, PeriodosRetificados.Periodo periodo) =>
        partes.SingleOrDefault(parte => string.Equals(chaveDe(parte).Valor, periodo.Chave, StringComparison.Ordinal))
        ?? throw new InvalidOperationException(
            $"A chave '{periodo.Chave}' não é de nenhuma parte do processo, e o corte da retificação só aceita partes que ele já tem.");
}
