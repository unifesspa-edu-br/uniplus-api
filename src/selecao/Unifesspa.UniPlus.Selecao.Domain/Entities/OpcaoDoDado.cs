namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// Opção que o processo declara para um dado cujas opções vêm do processo — por exemplo,
/// as edições do ENEM aceitas ou as cidades de prova —, congelada no edital. Os
/// dados de atendimento especializado não usam esta entidade: as suas opções vêm do
/// atendimento especializado (<see cref="AtendimentoEspecializado"/>).
/// </summary>
/// <remarks>
/// <see cref="EntityBase"/> puro (sem soft-delete): ver justificativa em <see cref="EtapaProcesso"/>.
/// </remarks>
public sealed class OpcaoDoDado : EntityBase, IParteDoProcesso
{
    public const int DadoCodigoMaxLength = FormaDoItem.DadoCodigoMaxLength;
    public const int CodigoMaxLength = 60;
    public const int RotuloMaxLength = 300;

    public Guid ProcessoSeletivoId { get; private set; }

    public string DadoCodigo { get; private set; } = string.Empty;

    public string Codigo { get; private set; } = string.Empty;

    public string Rotulo { get; private set; } = string.Empty;

    public int Ordem { get; private set; }

    private OpcaoDoDado() { }

    public static Result<OpcaoDoDado> Criar(string dadoCodigo, string? codigo, string? rotulo, int ordem)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dadoCodigo);

        string codigoNormalizado = codigo?.Trim() ?? string.Empty;
        string rotuloNormalizado = rotulo?.Trim() ?? string.Empty;
        List<FieldError> erros = ValidarOpcao(codigoNormalizado, rotuloNormalizado);
        return erros.Count > 0
            ? Result<OpcaoDoDado>.ValidationFailure(erros)
            : Result<OpcaoDoDado>.Success(new OpcaoDoDado
            {
                DadoCodigo = dadoCodigo,
                Codigo = codigoNormalizado,
                Rotulo = rotuloNormalizado,
                Ordem = ordem,
            });
    }

    private static List<FieldError> ValidarOpcao(string codigo, string rotulo)
    {
        List<FieldError> erros = [];
        if (codigo.Length is 0 or > CodigoMaxLength)
        {
            erros.Add(new("codigo", new DomainError(
                OpcoesDoDadoErrorCodes.CodigoInvalido,
                $"O código da opção é obrigatório e tem no máximo {CodigoMaxLength} caracteres.")));
        }
        if (rotulo.Length is 0 or > RotuloMaxLength)
        {
            erros.Add(new("rotulo", new DomainError(
                OpcoesDoDadoErrorCodes.RotuloInvalido,
                $"O rótulo da opção é obrigatório e tem no máximo {RotuloMaxLength} caracteres.")));
        }
        return erros;
    }

    void IParteDoProcesso.VincularProcesso(Guid processoSeletivoId) => ProcessoSeletivoId = processoSeletivoId;
}
