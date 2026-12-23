namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A regra de ordem de alocação enviada na retificação, como está no catálogo, ou a recusa da leitura dela.</summary>
public sealed record OrdemDeAlocacaoDaRetificacao(ReferenciaRegra? Regra, IReadOnlyList<ParteRecusada> Recusadas)
{
    public static OrdemDeAlocacaoDaRetificacao SemMudanca { get; } = new(null, []);

    public static OrdemDeAlocacaoDaRetificacao Ler(DeclaracoesDoDocumento declaracoes, CadastrosCitadosNoDocumento cadastros)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);
        ArgumentNullException.ThrowIfNull(cadastros);
        Result<ReferenciaRegra> lida = LeituraDaClassificacao.OrdemDeAlocacao(declaracoes.Classificacao?.RegraOrdemAlocacao, cadastros);
        return lida.IsSuccess ? new(lida.Value, []) : new(null, [.. LeituraDaClassificacao.RecusadasDoBloco(lida.Errors)]);
    }

    public OrigemNoDocumento Origem() => OrigemNoDocumento.SoComPartesRecusadas(Recusadas);
}
