namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.ProcessosSeletivos.Bancas;
using Domain.ProcessosSeletivos.Dados;
using Domain.ValueObjects;

using Kernel.Results;

internal static class DisponibilidadeDasBancasAoCongelar
{
    internal static IReadOnlyList<FieldError> Conferir(ProcessoSeletivo processo, CatalogoVivo catalogo)
    {
        ConfiguracaoDeclarada declaracao = processo.Declaracao();
        ConhecimentoDosDados conhecimento = ConhecimentoDosDados.Da(declaracao, CatalogoDosDadosCitadosDoVivo.De(catalogo.Dados));
        return ConferenciaDasCondicoesDosItensDasBancas.Conferir(declaracao, conhecimento, catalogo.PorCodigo.Keys.ToHashSet(StringComparer.Ordinal));
    }
}
