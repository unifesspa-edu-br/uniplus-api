namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;

/// <summary>
/// Quais itens de conferência com condição valem para a inscrição enviada, com as respostas dela na versão do formulário que ela fixou e a
/// modalidade em que foi convocada. A condição falsa e a que ainda não se pode determinar não valem.
/// </summary>
internal sealed class ItensDeConferenciaNaVersaoFixada(
    ContextoDaVersaoFixada contexto, IReadOnlyList<ItemDeConferencia> comCondicao, string modalidade) : IAvaliacaoNaVersaoFixada<IReadOnlySet<ChaveLocal>>
{
    private readonly DadosDasCondicoesNaVersaoFixada _dados = new(contexto, comCondicao.Select(static item => item.Predicado).OfType<PredicadoDnf>());

    public bool CalculaDadoDeData => _dados.CalculaDadoDeData;

    public RespostasPedidas Pedidas => _dados.Pedidas;

    public IReadOnlySet<ChaveLocal> Avaliar(
        RespostasLidasParaOEnquadramento lida, EnvioDasRespostas? envio, IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> datas)
    {
        IReadOnlyDictionary<string, DadoResolvido> dados =
            _dados.Resolver(lida, envio, datas, PublicoDosLugaresNaVersaoFixada.SoAModalidade(modalidade)).Dados;
        return comCondicao.Where(item => item.Predicado!.Avaliar(dados) == Ternario.Verdadeiro).Select(static item => item.Chave).ToHashSet();
    }
}
