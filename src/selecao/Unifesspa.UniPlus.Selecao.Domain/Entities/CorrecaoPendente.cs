namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class CorrecaoPendente
{
    private readonly HashSet<Guid> _arquivosRetirados;

    private CorrecaoPendente(Guid id, Guid inscricaoId, Guid preenchimentoId, FormularioDaInscricao formulario, IEnumerable<Guid> arquivosRetirados)
    {
        Id = id;
        InscricaoId = inscricaoId;
        PreenchimentoId = preenchimentoId;
        Formulario = formulario ?? throw new ArgumentNullException(nameof(formulario));
        _arquivosRetirados = new HashSet<Guid>(arquivosRetirados);
    }

    public Guid Id { get; }
    public Guid InscricaoId { get; }
    public Guid PreenchimentoId { get; }
    public FormularioDaInscricao Formulario { get; private set; }
    public IReadOnlyCollection<Guid> ArquivosRetirados => Array.AsReadOnly(_arquivosRetirados.ToArray());

    public static CorrecaoPendente Criar(Guid inscricaoId, Guid preenchimentoId, FormularioDaInscricao formularioEnviado) =>
        new(Guid.CreateVersion7(), inscricaoId, preenchimentoId, formularioEnviado, []);

    public static CorrecaoPendente Reidratar(Guid id, Guid inscricaoId, Guid preenchimentoId, FormularioDaInscricao formulario, IEnumerable<Guid> arquivosRetirados) =>
        new(id, inscricaoId, preenchimentoId, formulario, arquivosRetirados ?? throw new ArgumentNullException(nameof(arquivosRetirados)));

    public void TrocarFormulario(FormularioDaInscricao formulario) => Formulario = formulario ?? throw new ArgumentNullException(nameof(formulario));

    public Result Salvar(PreenchimentoDoCandidato recebido, RespostasAdmitidas admitidas, TitularDaInscricao titular)
    {
        Result<FormularioDaInscricao> resultado = Formulario.Salvar(recebido, admitidas, titular);
        if (resultado.IsFailure) return Result.ValidationFailure(resultado.Errors);
        Formulario = resultado.Value!;
        return Result.Success();
    }

    public void MarcarRetirada(Guid arquivoId) => _arquivosRetirados.Add(arquivoId);
    public void DesmarcarRetirada(Guid arquivoId) => _arquivosRetirados.Remove(arquivoId);
}
