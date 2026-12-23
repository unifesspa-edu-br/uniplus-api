namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os dados que a etapa analisa de uma inscrição enviada, com as respostas dela na versão do formulário que ela fixou e a
/// modalidade em que foi convocada.
/// </summary>
internal sealed class DadosAnalisadosNaVersaoFixada(ContextoDaVersaoFixada contexto, DadosQueAEtapaAnalisa daEtapa, string modalidade)
    : IAvaliacaoNaVersaoFixada<DadosAnalisados>
{
    private readonly DadosDasCondicoesNaVersaoFixada _dados = new(contexto, daEtapa.Citacoes(contexto.Configuracao.Definicao));

    public bool CalculaDadoDeData => _dados.CalculaDadoDeData;

    public RespostasPedidas Pedidas => _dados.Pedidas;

    public DadosAnalisados Avaliar(
        RespostasLidasParaOEnquadramento lida, EnvioDasRespostas? envio, IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> datas)
    {
        DadosResolvidosDaInscricao resolvidos = _dados.Resolver(lida, envio, datas, PublicoDosLugaresNaVersaoFixada.SoAModalidade(modalidade));
        return daEtapa.Apurar(resolvidos.Formulario);
    }
}
