namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

internal sealed record MomentoDaConferencia
{
    private MomentoDaConferencia(bool paginas, bool itens, bool termos, bool adiaFase)
    {
        JulgaPaginas = paginas;
        JulgaItensEGrupos = itens;
        JulgaTermos = termos;
        AdiaFase = adiaFase;
    }

    internal static readonly MomentoDaConferencia Publicacao = new(true, true, true, false);
    internal static readonly MomentoDaConferencia CriacaoDoFormulario = new(true, true, false, true);
    internal static readonly MomentoDaConferencia GravacaoDoCabecalho = new(true, false, false, true);
    internal static readonly MomentoDaConferencia GravacaoDosItens = new(false, true, false, true);
    internal static readonly MomentoDaConferencia GravacaoDosTermos = new(false, false, true, true);
    internal static readonly MomentoDaConferencia RemocaoDeFormulario = new(false, false, false, true);
    internal static readonly MomentoDaConferencia AplicacaoDeModelo = new(true, true, true, true);

    internal bool JulgaPaginas { get; }
    internal bool JulgaItensEGrupos { get; }
    internal bool JulgaTermos { get; }
    internal bool AdiaFase { get; }
    internal bool ConfereFormularioSemFase => AdiaFase;
}
