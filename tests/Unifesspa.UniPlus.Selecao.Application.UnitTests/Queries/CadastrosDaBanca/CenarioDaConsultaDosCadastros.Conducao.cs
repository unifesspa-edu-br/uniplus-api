namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

internal sealed partial class CenarioDaConsultaDosCadastros
{
    /// <summary>
    /// A permissão de conduzir continua concedida, mas passa a valer só enquanto quem consulta está na presidência ou na
    /// vice-presidência da banca.
    /// </summary>
    internal void ConduzirSoNaPresidenciaOuVice() => _acesso.ConduzirSoQuando(
        () => Designacao?.FuncaoNaBanca is FuncaoNaBanca.Presidencia or FuncaoNaBanca.VicePresidencia);
}
