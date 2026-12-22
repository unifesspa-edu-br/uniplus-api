namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;

/// <summary>
/// A avaliação que um ato faz das inscrições enviadas que fixaram a mesma versão do formulário e as mesmas opções de curso:
/// o que ler de cada inscrição e o que apurar dela.
/// </summary>
internal interface IAvaliacaoNaVersaoFixada<out TApurado>
{
    /// <summary>Se algum dado alcançado se calcula de uma data de referência, que vem das versões divulgadas.</summary>
    bool CalculaDadoDeData { get; }

    /// <summary>As respostas de que a avaliação depende: só elas são lidas.</summary>
    RespostasPedidas Pedidas { get; }

    /// <param name="datas">As datas de referência das versões divulgadas que introduziram cada dado para a inscrição.</param>
    TApurado Avaliar(RespostasLidasParaOEnquadramento lida, EnvioDasRespostas? envio, IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> datas);
}
