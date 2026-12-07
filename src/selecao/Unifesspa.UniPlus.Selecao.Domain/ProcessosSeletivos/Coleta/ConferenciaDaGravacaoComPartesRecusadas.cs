namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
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

    /// <summary>Confere os códigos enviados para incluir ocorrências recusadas na detecção de ambiguidades.</summary>
    public static IReadOnlyList<FieldError> RecusasDosCodigosEnviados(ConfiguracaoDeclarada configuracao, CodigoDoFormulario codigo,
        IReadOnlyList<ItemDoGrafo> itens, IReadOnlyList<GrupoDoGrafo>? grupos, CatalogoDosDadosCitados catalogo)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        if (configuracao.Coleta.FormularioDe(codigo) is not { } formulario) return [];
        grupos ??= ColetaEnviada.GruposParaGrafo(configuracao.Coleta.GruposDo(formulario));
        HashSet<string> conferidos = CodigosConferidos(itens, grupos);
        return [.. RecusasDosCodigos(configuracao, formulario, itens, grupos, catalogo)
            .Where(erro => erro.Origem is { } origem && conferidos.Contains(origem))];
    }

    private static HashSet<string> CodigosConferidos(IReadOnlyList<ItemDoGrafo> itens, IReadOnlyList<GrupoDoGrafo> grupos) =>
        [.. itens.Select(static item => item.DadoCodigo)
            .Concat(grupos.SelectMany(static grupo => grupo.Subitens.Select(static campo => campo.DadoCodigo)))
            .Where(FormaDoItem.CodigoPodeSerRepetidoNaMensagem),
            .. grupos.Select(static grupo => grupo.Codigo).Where(FormaDoGrupo.CodigoTemFormaValida)];
}
