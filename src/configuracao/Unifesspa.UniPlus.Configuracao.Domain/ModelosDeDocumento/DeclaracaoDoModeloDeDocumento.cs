namespace Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record DeclaracaoDoModeloDeDocumento(string? Nome, string? Descricao, Guid? TipoDeDocumentoId)
{
    internal IReadOnlyList<FieldError> Recusas()
    {
        List<FieldError> erros = [];
        ConferirNome(erros);
        if (Descricao?.Trim().Length > 1000)
            erros.Add(new("descricao", new(ModeloDeDocumentoDoCadastroErrorCodes.DescricaoTamanho, "A descrição tem no máximo 1.000 caracteres.")));
        if (TipoDeDocumentoId is null || TipoDeDocumentoId == Guid.Empty)
            erros.Add(new("tipoDeDocumentoId", new(ModeloDeDocumentoDoCadastroErrorCodes.TipoDocumentoObrigatorio, "Informe o tipo de documento.")));

        return erros;
    }
    private void ConferirNome(List<FieldError> erros)
    {
        if (string.IsNullOrWhiteSpace(Nome))
            erros.Add(new("nome", new(ModeloDeDocumentoDoCadastroErrorCodes.NomeObrigatorio, "Informe o nome do modelo.")));
        else if (Nome.Trim().Length > LimitesDoModeloDeDocumento.TamanhoMaximoDoNome)
            erros.Add(new("nome", new(ModeloDeDocumentoDoCadastroErrorCodes.NomeTamanho, $"O nome do modelo tem no máximo {LimitesDoModeloDeDocumento.TamanhoMaximoDoNome} caracteres.")));
    }
}
