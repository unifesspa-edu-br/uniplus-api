namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta.RegrasDaColeta;

/// <summary>Confere códigos e citações na gravação com partes recusadas.</summary>
public static class ConferenciaDaGravacaoComPartesRecusadas
{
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

    internal static ColetaEnviada PrepararColeta(ConfiguracaoDeclarada configuracao, CodigoDoFormulario codigo,
        IReadOnlyList<ItemEnviado> itens, IReadOnlyList<GrupoEnviado>? grupos, PosicoesEnviadas posicoes)
    {
        if (grupos is not null) return new(itens, grupos, posicoes);
        IReadOnlyList<GrupoColetado> finais = configuracao.Coleta.FormularioDe(codigo) is { } formulario
            ? GruposFinais(configuracao, formulario, null) : [];
        return new(itens, ColetaEnviada.GruposDosAceitos(finais), posicoes);
    }

    internal static IReadOnlyList<FieldError> RecusasDosCodigosEnviados(ConfiguracaoDeclarada configuracao, CodigoDoFormulario codigo,
        ColetaEnviada enviada, CatalogoDosDadosCitados catalogo)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        if (configuracao.Coleta.FormularioDe(codigo) is not { } formulario) return [];
        HashSet<string> conferidos = [.. enviada.CodigosDosItens(), .. enviada.CodigosDosGrupos()];
        return [.. RecusasDosCodigos(configuracao, formulario, enviada.TodosOsItensParaGrafo(), enviada.TodosOsGruposParaGrafo(), catalogo)
            .Where(erro => erro.Origem is { } origem && conferidos.Contains(origem))];
    }

    internal static IReadOnlyList<FieldError> ConferirEstrutura(ConfiguracaoDeclarada configuracao, CodigoDoFormulario codigo,
        ColetaEnviada enviada, CatalogoDosDadosCitados catalogo, IReadOnlyList<FieldError> citacoes) =>
        configuracao.Coleta.FormularioDe(codigo) is { } formulario
            ? ConferirDadosColetados(configuracao, formulario, enviada, catalogo, citacoes).Errors : citacoes;

}
