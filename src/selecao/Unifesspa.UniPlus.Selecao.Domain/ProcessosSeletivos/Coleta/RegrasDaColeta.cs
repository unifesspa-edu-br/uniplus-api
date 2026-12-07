namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class RegrasDaColeta
{
    public const string MensagemDeColisao = "O código do cálculo já é usado por um dado ou grupo do formulário. Escolha outro código.";
    private static string CaminhoNoDocumento(int posicao) => $"coleta.calculosDosDados[{posicao}].codigoDoDado";
    internal static Result<MudancaDaConfiguracao> Planejar(
        ConfiguracaoDeclarada configuracao,
        CodigoDoFormulario codigo, IReadOnlyList<DadoColetado> dadosColetados,
        IReadOnlyList<GrupoColetado>? grupos, CatalogoDosDadosCitados catalogo, PosicoesEnviadas enviadas)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(enviadas);
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(codigo);

        if (configuracao.Coleta.FormularioDe(codigo) is not { } formulario)
            return Result<MudancaDaConfiguracao>.Failure(RegrasDosFormularios.FormularioNaoEncontrado());

        IReadOnlyList<GrupoColetado> gruposFinais = GruposFinais(configuracao, formulario, grupos);
        return PlanejarItens(configuracao, formulario, dadosColetados, gruposFinais, catalogo, enviadas);
    }

    public static IReadOnlyList<FieldError> ConferirCitacoesDosItensAceitos(ConfiguracaoDeclarada configuracao, CodigoDoFormulario codigo,
        IReadOnlyList<DadoColetado> aceitos, IReadOnlyList<GrupoColetado>? gruposAceitos, CatalogoDosDadosCitados catalogo,
        PosicoesEnviadas enviadas, IReadOnlySet<string> codigosRecusados)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(enviadas);
        if (configuracao.Coleta.FormularioDe(codigo) is not { } formulario) return [];
        List<DadoColetado> dados = [.. aceitos.Where(d => !codigosRecusados.Contains(d.DadoCodigo))];
        (IReadOnlyList<GrupoColetado>? restantes, IReadOnlySet<string> naoJulgados) =
            RetirarGruposRecusados(gruposAceitos, codigosRecusados);
        IReadOnlyList<GrupoColetado> grupos = GruposFinais(configuracao, formulario, restantes);
        MudancaDaConfiguracao troca = CriarTroca(configuracao, formulario, dados, grupos);
        IReadOnlyList<FieldError> codigos = RecusasDosCodigosDaColeta(configuracao, formulario, dados, grupos, catalogo);
        return ConferirCitacoesComCodigos(configuracao, troca, catalogo,
            GravacaoNoFormulario.DosItens(formulario, enviadas) with { DadosNaoJulgados = naoJulgados }, codigos);
    }

    private static (IReadOnlyList<GrupoColetado>? Restantes, IReadOnlySet<string> NaoJulgados) RetirarGruposRecusados(
        IReadOnlyList<GrupoColetado>? grupos, IReadOnlySet<string> codigosRecusados)
    {
        if (grupos is null) return (null, codigosRecusados);
        List<GrupoColetado> retirados = [.. grupos.Where(g => codigosRecusados.Contains(g.Codigo))];
        HashSet<string> naoJulgados = [.. codigosRecusados, .. retirados.SelectMany(static g => g.Subitens.Select(static c => c.DadoCodigo))];
        return ([.. grupos.Where(g => !retirados.Contains(g))], naoJulgados);
    }

    // Sem grupos informados, os do formulário ficam como estão.
    private static IReadOnlyList<GrupoColetado> GruposFinais(ConfiguracaoDeclarada configuracao,
        FormularioProcesso formulario, IReadOnlyList<GrupoColetado>? informados) =>
        informados ?? [.. configuracao.Coleta.GruposDo(formulario)];

    private static Result<MudancaDaConfiguracao> PlanejarItens(ConfiguracaoDeclarada configuracao, FormularioProcesso formulario,
        IReadOnlyList<DadoColetado> dados, IReadOnlyList<GrupoColetado> grupos, CatalogoDosDadosCitados catalogo, PosicoesEnviadas enviadas)
    {
        MudancaDaConfiguracao mudanca = CriarTroca(configuracao, formulario, dados, grupos);
        IReadOnlyList<FieldError> citacoes = ConferirCitacoes(configuracao, mudanca, catalogo, GravacaoNoFormulario.DosItens(formulario, enviadas), dados, grupos);
        Result conferencia = ConferirDadosColetados(configuracao, formulario, dados, grupos, catalogo, citacoes);
        if (conferencia.IsFailure) return Result<MudancaDaConfiguracao>.ValidationFailure(conferencia.Errors);
        VincularAoFormulario(formulario, dados, grupos);
        return Result<MudancaDaConfiguracao>.Success(mudanca);
    }

    internal static IReadOnlyList<FieldError> ConferirCitacoes(ConfiguracaoDeclarada configuracao, MudancaDaConfiguracao mudanca,
        CatalogoDosDadosCitados catalogo, GravacaoNoFormulario gravacao, IReadOnlyList<DadoColetado> dados, IReadOnlyList<GrupoColetado> grupos)
    {
        IReadOnlyList<FieldError> codigos = RecusasDosCodigosDaColeta(configuracao, gravacao.Dono, dados, grupos, catalogo);
        return [.. codigos, .. ConferirCitacoesComCodigos(configuracao, mudanca, catalogo, gravacao, codigos)];
    }

    private static IReadOnlyList<FieldError> ConferirCitacoesComCodigos(ConfiguracaoDeclarada configuracao, MudancaDaConfiguracao mudanca,
        CatalogoDosDadosCitados catalogo, GravacaoNoFormulario gravacao, IReadOnlyList<FieldError> codigos) =>
        ConferenciaDaMudancaDosFormularios.Conferir(configuracao, mudanca, catalogo,
            gravacao.ComCodigosRepetidos(RegrasDosFormularios.CodigosRepetidos(codigos)));

    /// <summary>Confere os códigos enviados para incluir ocorrências recusadas na detecção de ambiguidades.</summary>
    public static IReadOnlyList<FieldError> RecusasDosCodigosEnviados(ConfiguracaoDeclarada configuracao, CodigoDoFormulario codigo,
        IReadOnlyList<ItemDoGrafo> itens, IReadOnlyList<GrupoDoGrafo>? grupos, CatalogoDosDadosCitados catalogo)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        if (configuracao.Coleta.FormularioDe(codigo) is not { } formulario) return [];
        grupos ??= GruposParaGrafo(configuracao.Coleta.GruposDo(formulario));
        HashSet<string> conferidos = CodigosConferidos(itens, grupos);
        return [.. RecusasDosCodigos(configuracao, formulario, itens, grupos, catalogo)
            .Where(erro => erro.Origem is { } origem && conferidos.Contains(origem))];
    }

    private static HashSet<string> CodigosConferidos(IReadOnlyList<ItemDoGrafo> itens, IReadOnlyList<GrupoDoGrafo> grupos) =>
        [.. itens.Select(static item => item.DadoCodigo)
            .Concat(grupos.SelectMany(static grupo => grupo.Subitens.Select(static campo => campo.DadoCodigo)))
            .Where(FormaDoItem.CodigoPodeSerRepetidoNaMensagem),
            .. grupos.Select(static grupo => grupo.Codigo).Where(FormaDoGrupo.CodigoTemFormaValida)];

    /// <summary>Os códigos que tornam a coleta ambígua.</summary>
    internal static IReadOnlyList<FieldError> RecusasDosCodigosDaColeta(
        ConfiguracaoDeclarada configuracao, FormularioProcesso formulario,
        IReadOnlyList<DadoColetado> dados, IReadOnlyList<GrupoColetado> grupos, CatalogoDosDadosCitados catalogo) =>
        RecusasDosCodigos(configuracao, formulario, ItensParaGrafo(dados), GruposParaGrafo(grupos), catalogo);

    private static IReadOnlyList<FieldError> RecusasDosCodigos(ConfiguracaoDeclarada configuracao, FormularioProcesso formulario,
        IReadOnlyList<ItemDoGrafo> itens, IReadOnlyList<GrupoDoGrafo> grupos, CatalogoDosDadosCitados catalogo) =>
        MontarRecusasDosCodigos(configuracao, itens, grupos, UnicidadeDosItens(configuracao, formulario, itens, grupos, catalogo));

    private static IReadOnlyList<ItemDoGrafo> ItensParaGrafo(IEnumerable<DadoColetado> dados) =>
        [.. dados.Select(static dado => dado.ParaGrafo())];

    private static IReadOnlyList<GrupoDoGrafo> GruposParaGrafo(IEnumerable<GrupoColetado> grupos) =>
        [.. grupos.Select(static grupo => grupo.ParaGrafo())];

    private static IReadOnlyList<FieldError> MontarRecusasDosCodigos(ConfiguracaoDeclarada configuracao,
        IReadOnlyList<ItemDoGrafo> dados, IReadOnlyList<GrupoDoGrafo> grupos, IReadOnlyList<FieldError> unicidade)
    {
        IReadOnlyList<FieldError> colisoes = ColisoesDaColetaEditada(configuracao, dados, grupos);
        HashSet<string> colididos = [.. colisoes.Select(static erro => erro.Origem).OfType<string>()];
        return [.. colisoes, .. unicidade
            .Where(erro => erro.Error.Code == GrafoFormularioErrorCodes.DadoDuplicado && erro.Origem is { } codigo && !colididos.Contains(codigo))
            .DistinctBy(static erro => erro.Origem, StringComparer.Ordinal)];
    }

    private static IReadOnlyList<FieldError> UnicidadeDosItens(ConfiguracaoDeclarada configuracao, FormularioProcesso formulario,
        IReadOnlyList<ItemDoGrafo> dados, IReadOnlyList<GrupoDoGrafo> grupos, CatalogoDosDadosCitados catalogo)
    {
        Dictionary<string, IReadOnlyCollection<string>> derivacoes = CitacoesDosFormularios.DependenciasDasDerivacoes(configuracao, catalogo);
        HashSet<string> conhecidos = CitacoesDosFormularios.CitaveisComOsDadosCalculados(configuracao, formulario.Declarado, catalogo, derivacoes);
        return GrafoDoFormulario.ConferirUnicidade(dados, grupos, conhecidos, derivacoes);
    }

    internal static IReadOnlyList<FieldError> RecusasDaOrdem(ConfiguracaoDeclarada configuracao, FormularioProcesso formulario,
        IReadOnlyList<DadoColetado> dados, IReadOnlyList<GrupoColetado> grupos, CatalogoDosDadosCitados catalogo) =>
        PrimeiraRecusaDeOrdem(UnicidadeDosItens(configuracao, formulario,
            ItensParaGrafo(dados), GruposParaGrafo(grupos), catalogo));

    private static IReadOnlyList<FieldError> PrimeiraRecusaDeOrdem(IReadOnlyList<FieldError> unicidade) =>
        [.. unicidade.Where(static erro => erro.Error.Code == GrafoFormularioErrorCodes.OrdemDuplicada).Take(1)];

    internal static (IReadOnlyList<FieldError> Codigos, IReadOnlyList<FieldError> Ordem) RecusasDeCodigoEOrdemDaCopia(
        ConfiguracaoDeclarada configuracao, FormularioProcesso formulario, IReadOnlyList<DadoColetado> dados,
        IReadOnlyList<GrupoColetado> grupos, CatalogoDosDadosCitados catalogo)
    {
        IReadOnlyList<ItemDoGrafo> itens = ItensParaGrafo(dados);
        IReadOnlyList<GrupoDoGrafo> gruposDoGrafo = GruposParaGrafo(grupos);
        IReadOnlyList<FieldError> unicidade = UnicidadeDosItens(configuracao, formulario, itens, gruposDoGrafo, catalogo);
        return (MontarRecusasDosCodigos(configuracao, itens, gruposDoGrafo, unicidade), PrimeiraRecusaDeOrdem(unicidade));
    }

    /// <summary>
    /// Sai tudo o que o formulário coletava, itens e campos dos grupos, e entram os itens e os grupos
    /// novos, já vinculados a ele.
    /// </summary>
    internal static MudancaDaConfiguracao PlanejarTroca(
        ConfiguracaoDeclarada configuracao,
        FormularioProcesso formulario,
        IReadOnlyList<DadoColetado> dadosColetados,
        IReadOnlyList<GrupoColetado> grupos)
    {
        MudancaDaConfiguracao mudanca = CriarTroca(configuracao, formulario, dadosColetados, grupos);
        VincularAoFormulario(formulario, dadosColetados, grupos);
        return mudanca;
    }

    private static MudancaDaConfiguracao CriarTroca(ConfiguracaoDeclarada configuracao, FormularioProcesso formulario,
        IReadOnlyList<DadoColetado> dadosColetados, IReadOnlyList<GrupoColetado> grupos) => new()
        {
            Campos = Troca.Substituindo(
                configuracao.Coleta.CamposDo(formulario),
                [.. dadosColetados, .. grupos.SelectMany(static g => g.Subitens)]),
            GruposColetados = Troca.Substituindo(configuracao.Coleta.GruposDo(formulario), grupos),
        };

    private static void VincularAoFormulario(
        FormularioProcesso formulario, IReadOnlyList<DadoColetado> dadosColetados, IReadOnlyList<GrupoColetado> grupos)
    {
        foreach (DadoColetado dado in dadosColetados)
        {
            dado.VincularFormulario(formulario);
        }

        foreach (GrupoColetado grupo in grupos)
        {
            grupo.VincularFormulario(formulario);
        }
    }

    internal static Result ConferirDerivacoes(ConfiguracaoDeclarada configuracao, IReadOnlyList<ConfiguracaoDerivacaoDado> regrasDerivacao, Func<int, string> caminho)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        List<FieldError> recusas = [.. ColisoesDasDerivacoes(configuracao, regrasDerivacao, caminho), .. RecusasDasDerivacoes(regrasDerivacao, caminho)];
        return recusas.Count > 0 ? Result.ValidationFailure(recusas) : Result.Success();
    }

    private static List<FieldError> RecusasDasDerivacoes(IReadOnlyList<ConfiguracaoDerivacaoDado> derivacoes, Func<int, string> caminho)
    {
        HashSet<string> codigos = new(StringComparer.Ordinal);
        List<FieldError> recusas = [];
        for (int i = 0; i < derivacoes.Count; i++)
        {
            if (RecusaDaDerivacao(derivacoes[i].CodigoDado, codigos) is { } recusa)
            {
                recusas.Add(new FieldError(caminho(i), recusa));
            }
        }

        return recusas;
    }

    private static DomainError? RecusaDaDerivacao(string codigo, HashSet<string> codigos)
    {
        if (CalculadosPelaOfertaDeVagas.Dados.Contains(codigo))
        {
            return DerivacoesDaOferta.RecusaDeConfiguracao();
        }

        if (!codigos.Add(codigo))
        {
            return new DomainError(ConfiguracaoDerivacaoDadoErrorCodes.CodigoDadoDuplicado,
                "Há dado do candidato com mais de uma configuração de derivação neste processo.");
        }

        return null;
    }

    internal static IReadOnlyList<FieldError> ColisoesDasDerivacoes(
        ConfiguracaoDeclarada configuracao, IReadOnlyList<ConfiguracaoDerivacaoDado> derivacoes, Func<int, string>? caminho = null) =>
        ConferirColisoesDasDerivacoes(derivacoes, caminho ?? CaminhoNoDocumento,
            CodigosDaColeta(ItensParaGrafo(configuracao.Coleta.Campos), GruposParaGrafo(configuracao.Coleta.GruposColetados)));

    private static IEnumerable<string> CodigosDaColeta(IEnumerable<ItemDoGrafo> dados, IEnumerable<GrupoDoGrafo> grupos) =>
        dados.Select(static dado => dado.DadoCodigo)
            .Concat(grupos.SelectMany(static grupo => grupo.Subitens.Select(static campo => campo.DadoCodigo).Append(grupo.Codigo)));

    /// <summary>Confere se os códigos dos cálculos já são usados na coleta.</summary>
    private static IReadOnlyList<FieldError> ConferirColisoesDasDerivacoes(
        IReadOnlyList<ConfiguracaoDerivacaoDado> derivacoes, Func<int, string> caminho, IEnumerable<string> codigosDaColeta)
    {
        ArgumentNullException.ThrowIfNull(derivacoes);
        ArgumentNullException.ThrowIfNull(codigosDaColeta);
        HashSet<string> codigos = new(codigosDaColeta, StringComparer.Ordinal);
        return [.. derivacoes.Select((derivacao, posicao) => (derivacao, posicao))
            .Where(item => codigos.Contains(item.derivacao.CodigoDado))
            .Select(item => new FieldError(caminho(item.posicao),
                new DomainError(ConfiguracaoDerivacaoDadoErrorCodes.CodigoDadoDuplicado,
                    MensagemDeColisao), Origem: item.derivacao.CodigoDado))];
    }

    internal static Result<PlanoDaRecopiaDoCatalogo> PlanejarRecopia(
        ConfiguracaoDeclarada configuracao, IReadOnlyDictionary<string, CopiaDoItemNoCatalogo> catalogo, IReadOnlySet<string> dadosJaColetados,
        IReadOnlySet<DadoColetado>? ignorados = null)
    {
        IReadOnlyList<RecusaDaCopiaDoItem> recusas = ConferirCopiasDoCatalogo(configuracao, catalogo, dadosJaColetados, ignorados);
        if (recusas.Count > 0)
        {
            return Result<PlanoDaRecopiaDoCatalogo>.ValidationFailure([.. recusas.Select(static r => r.Erro)]);
        }

        return Result<PlanoDaRecopiaDoCatalogo>.Success(new PlanoDaRecopiaDoCatalogo(
            [.. configuracao.Coleta.Campos
                .Where(item => !(ignorados?.Contains(item) ?? false) && catalogo.ContainsKey(item.DadoCodigo))
                .Select(item => (item, catalogo[item.DadoCodigo], dadosJaColetados.Contains(item.DadoCodigo)))]));
    }

    /// <summary>
    /// Confere, sem mudar o processo, a cópia que cada item e cada campo de grupo tirou do catálogo
    /// — formato e classificação de proteção — e devolve a recusa de cada um com o item de origem,
    /// para quem chama dizer onde ele está. O dado que alguma versão publicada já coletou não é
    /// conferido: a retificação não troca os eixos dele. Acumula todas as recusas (ADR-0125).
    /// </summary>
    /// <param name="catalogo">A cópia que o catálogo de hoje tem de cada dado, por código.</param>
    /// <param name="dadosJaColetados">Os dados que alguma versão publicada coletou, por código ordinal.</param>
    public static IReadOnlyList<RecusaDaCopiaDoItem> ConferirCopiasDoCatalogo(
        ConfiguracaoDeclarada configuracao,
        IReadOnlyDictionary<string, CopiaDoItemNoCatalogo> catalogo, IReadOnlySet<string> dadosJaColetados,
        IReadOnlySet<DadoColetado>? ignorados = null)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(dadosJaColetados);

        return [.. RecusasDasCopias(configuracao.Coleta.Campos.Where(item => !(ignorados?.Contains(item) ?? false)), catalogo, dadosJaColetados)];
    }

    internal static IEnumerable<RecusaDaCopiaDoItem> RecusasDasCopias(
        IEnumerable<DadoColetado> itens, IReadOnlyDictionary<string, CopiaDoItemNoCatalogo> catalogo, IReadOnlySet<string> dadosJaColetados)
    {
        foreach (DadoColetado item in itens)
        {
            if (dadosJaColetados.Contains(item.DadoCodigo) || !catalogo.TryGetValue(item.DadoCodigo, out CopiaDoItemNoCatalogo? copia))
                continue;
            foreach (FieldError erro in item.ConferirCopiaDoCatalogo(copia).Errors)
                yield return new RecusaDaCopiaDoItem(item, erro);
        }
    }

    /// <summary>Confere a estrutura e as recusas já apuradas da coleta, sem alterar o processo.</summary>
    internal static Result ConferirDadosColetados(
        ConfiguracaoDeclarada configuracao, FormularioProcesso formulario, IReadOnlyList<DadoColetado> dadosColetados,
        IReadOnlyList<GrupoColetado> grupos, CatalogoDosDadosCitados catalogo, IReadOnlyList<FieldError> citacoes)
    {
        List<FieldError> recusas = [.. RecusasSemSecao(configuracao, formulario, dadosColetados, grupos, catalogo, citacoes),
            .. EstruturaFormulario.ValidarItens(formulario.Estrutura,
                CitacoesDosFormularios.ParaEstrutura(dadosColetados, grupos), secaoObrigatoria: false)];
        return recusas.Count > 0 ? Result.ValidationFailure(recusas) : Result.Success();
    }

    private static IReadOnlyList<FieldError> ColisoesDaColetaEditada(
        ConfiguracaoDeclarada configuracao, IReadOnlyList<ItemDoGrafo> dados, IReadOnlyList<GrupoDoGrafo> grupos) =>
        ConferirColisoesDasDerivacoes(configuracao.Coleta.RegrasDerivacao, posicao =>
            dados.Any(dado => dado.DadoCodigo == configuracao.Coleta.RegrasDerivacao[posicao].CodigoDado) ? "itens" : "grupos",
            CodigosDaColeta(dados, grupos));

    internal static IReadOnlyList<FieldError> RecusasSemSecao(
        ConfiguracaoDeclarada configuracao, FormularioProcesso formulario, IReadOnlyList<DadoColetado> dados,
        IReadOnlyList<GrupoColetado> grupos, CatalogoDosDadosCitados catalogo, IReadOnlyList<FieldError> citacoes)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        UnicidadeEntreFormularios unicidade = new(configuracao, formulario, dados, grupos);
        return [.. ConferirForma(configuracao, formulario, dados, grupos).Errors,
            .. RecusasDaOrdem(configuracao, formulario, dados, grupos, catalogo), .. citacoes,
            .. unicidade.ConferirCodigos().Errors, .. unicidade.ConferirProdutor().Errors];
    }

    private static Result ConferirForma(
        ConfiguracaoDeclarada configuracao, FormularioProcesso formulario, IReadOnlyList<DadoColetado> dados, IReadOnlyList<GrupoColetado> grupos)
    {
        List<FieldError> recusas = [.. FormaDoItem.ValidarQuantidade(CitacoesDosFormularios.QuantidadeNoTeto(dados.Count, grupos)),
            .. Impedimento.ConferirDeclaracao(configuracao.Estrutura(formulario.Declarado), dados.Select(static f => f.Impedimento))];
        return recusas.Count > 0 ? Result.ValidationFailure(recusas) : Result.Success();
    }

}
