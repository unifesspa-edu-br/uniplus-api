namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

/// <summary>O que rege um julgamento para a pessoa que atua nele, em um instante.</summary>
/// <param name="NumeroDaVersaoRegente">A versão do edital cujos motivos e regra de deliberação valem.</param>
/// <param name="Inicio">O fim do prazo de recurso e o que falta reexaminar; só com os dois vencidos a banca julga.</param>
/// <param name="Atuacao">
/// A pessoa com a banca e a regra; nula quando o sistema não sabe aplicar a regra de deliberação da banca, quando não se sabe
/// quem avaliou onde isso decide quem julga, ou quando a banca está impedida.
/// </param>
internal sealed record CondicoesDoJulgamento(int NumeroDaVersaoRegente, InicioDoJulgamento Inicio, AtuacaoNoJulgamento? Atuacao)
{
    /// <summary>
    /// Se a banca não pode julgar o recurso desta pessoa. Confira antes da atuação: a resposta é a de quem não tem permissão.
    /// </summary>
    public bool BancaImpedida { get; init; }
}
