namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal sealed record GravacaoNoFormulario
{
    private GravacaoNoFormulario(FormularioProcesso dono, FormularioProcesso conteudo, MomentoDaConferencia momento, PosicoesEnviadas posicoes)
    {
        ArgumentNullException.ThrowIfNull(dono);
        ArgumentNullException.ThrowIfNull(conteudo);
        ArgumentNullException.ThrowIfNull(posicoes);
        Dono = dono;
        Conteudo = conteudo;
        Momento = momento;
        Posicoes = posicoes;
    }

    internal FormularioProcesso Dono { get; }
    internal FormularioProcesso Conteudo { get; }
    internal MomentoDaConferencia Momento { get; }
    internal PosicoesEnviadas Posicoes { get; }
    internal IReadOnlySet<string> DadosNaoJulgados { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    internal IReadOnlySet<string> CodigosRepetidos { get; private init; } = new HashSet<string>(StringComparer.Ordinal);

    internal GravacaoNoFormulario ComCodigosRepetidos(IReadOnlySet<string> codigos) => this with
    {
        CodigosRepetidos = codigos,
        DadosNaoJulgados = new HashSet<string>(DadosNaoJulgados.Concat(codigos), StringComparer.Ordinal),
    };

    internal static GravacaoNoFormulario DaCriacao(FormularioProcesso formulario, PosicoesEnviadas posicoes) =>
        new(formulario, formulario, MomentoDaConferencia.CriacaoDoFormulario, posicoes);

    internal static GravacaoNoFormulario DosItens(FormularioProcesso dono, PosicoesEnviadas posicoes) =>
        new(dono, dono, posicoes.Grupos.Count > 0 ? MomentoDaConferencia.GravacaoDosItens : MomentoDaConferencia.GravacaoDosItensSemGrupos, posicoes);

    internal static GravacaoNoFormulario DosTermos(FormularioProcesso dono, PosicoesEnviadas posicoes) =>
        new(dono, dono, MomentoDaConferencia.GravacaoDosTermos, posicoes);

    internal static GravacaoNoFormulario DaRemocao(FormularioProcesso dono) =>
        new(dono, dono, MomentoDaConferencia.RemocaoDeFormulario, PosicoesEnviadas.Nenhuma);

    internal static GravacaoNoFormulario DoCabecalho(FormularioProcesso dono, FormularioProcesso conteudo, PosicoesEnviadas posicoes) =>
        new(dono, conteudo, MomentoDaConferencia.GravacaoDoCabecalho, posicoes);

    internal static GravacaoNoFormulario DaAplicacaoDeModelo(FormularioProcesso dono, FormularioProcesso conteudo, PosicoesEnviadas posicoes) =>
        new(dono, conteudo, MomentoDaConferencia.AplicacaoDeModelo, posicoes);
}
