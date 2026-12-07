namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

internal sealed record MomentoDaConferencia
{
    private MomentoDaConferencia(bool paginas, bool itens, bool grupos, bool termos, bool adiaFase)
    {
        JulgaPaginas = paginas;
        JulgaItens = itens;
        JulgaGrupos = grupos;
        JulgaTermos = termos;
        AdiaFase = adiaFase;
    }

    internal static readonly MomentoDaConferencia Publicacao = new(true, true, true, true, false);
    internal static readonly MomentoDaConferencia CriacaoDoFormulario = new(true, true, true, false, true);
    internal static readonly MomentoDaConferencia GravacaoDoCabecalho = new(true, false, false, false, true);
    internal static readonly MomentoDaConferencia GravacaoDosItens = new(false, true, true, false, true);
    internal static readonly MomentoDaConferencia GravacaoDosItensSemGrupos = new(false, true, false, false, true);
    internal static readonly MomentoDaConferencia GravacaoDosTermos = new(false, false, false, true, true);
    internal static readonly MomentoDaConferencia RemocaoDeFormulario = new(false, false, false, false, true);
    internal static readonly MomentoDaConferencia AplicacaoDeModelo = new(true, true, true, true, true);

    internal bool JulgaPaginas { get; }
    internal bool JulgaItens { get; }
    internal bool JulgaGrupos { get; }
    internal bool JulgaTermos { get; }
    internal bool AdiaFase { get; }
}
