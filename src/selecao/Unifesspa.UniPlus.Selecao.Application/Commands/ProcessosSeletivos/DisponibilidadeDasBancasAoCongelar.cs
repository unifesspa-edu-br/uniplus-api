namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.ProcessosSeletivos.Bancas;
using Domain.ProcessosSeletivos.Dados;
using Domain.ValueObjects;

using Kernel.Results;

/// <summary>
/// Confere, quando a cópia dos cadastros é recusada, se os dados das condições das bancas e do público das etapas existem onde elas atuam.
/// Recebe a declaração com a origem do documento: sem ela, o dado de parte não adotada seria acusado de faltar.
/// </summary>
internal static class DisponibilidadeDasBancasAoCongelar
{
    internal static IReadOnlyList<FieldError> Conferir(ConfiguracaoDeclarada declaracao, CatalogoVivo catalogo)
    {
        ConhecimentoDosDados conhecimento = ConhecimentoDosDados.Da(declaracao, CatalogoDosDadosCitadosDoVivo.De(catalogo.Dados));
        return ConferenciaDasCondicoesDosItensDasBancas.Conferir(declaracao, conhecimento, catalogo.PorCodigo.Keys.ToHashSet(StringComparer.Ordinal));
    }
}
