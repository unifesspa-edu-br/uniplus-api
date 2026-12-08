namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using System.Text;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Confere, sem I/O, a declaração de um tipo de documento e devolve os campos já normalizados, ou todas as recusas de uma
/// vez (ADR-0125), cada uma rotulada pelo campo declarado.
/// </summary>
internal sealed class ValidacaoDoTipoDocumento(DeclaracaoDoTipoDocumento declaracao)
{
    private const int NomeMinLength = 2;
    private const int NomeMaxLength = TamanhosMaximosDosDocumentos.NomeDoTipo;
    private const int DescricaoMaxLength = 1000;

    private readonly List<FieldError> _erros = [];

    private CodigoTipoDocumento? _codigo;
    private string? _nome;
    private string? _categoria;
    private IReadOnlyList<FormatoDoTipoDeDocumento>? _formatos;

    public Result<CamposDoTipoDocumento> Resolver()
    {
        ConferirCodigo();
        ConferirNome();
        ConferirDescricao();
        ConferirCategoria();
        ConferirFormatosAceitos();
        ConferirTamanhoMaximo();

        Result<ProtecaoDeDados> protecao = ConferirProtecao();

        return _erros.Count > 0
            ? Result<CamposDoTipoDocumento>.ValidationFailure(_erros)
            : Result<CamposDoTipoDocumento>.Success(Montar(protecao.Value));
    }

    private CamposDoTipoDocumento Montar(ProtecaoDeDados protecao) =>
        new(
            _codigo!,
            _nome!,
            Opcional(declaracao.Descricao),
            _categoria!,
            _formatos!,
            declaracao.TamanhoMaximoBytes!.Value,
            protecao);

    // Obrigatoriedade e formato são do value object: ele é a única definição do que conta
    // como código, e a mesma que o conversor aplica na reidratação.
    private void ConferirCodigo()
    {
        Result<CodigoTipoDocumento> codigo = CodigoTipoDocumento.Criar(declaracao.Codigo);
        if (codigo.IsFailure)
        {
            _erros.Add(new("codigo", codigo.Error!));
            return;
        }

        _codigo = codigo.Value;
    }

    private void ConferirNome()
    {
        string? nome = declaracao.Nome?.Trim();
        _nome = Conferido("nome", nome, RecusaDoNome(nome));
    }

    private static DomainError? RecusaDoNome(string? nome) =>
        string.IsNullOrEmpty(nome)
            ? new(TipoDocumentoErrorCodes.NomeObrigatorio, "Nome do tipo de documento é obrigatório.")
            : nome.Length is < NomeMinLength or > NomeMaxLength
                ? new(
                    TipoDocumentoErrorCodes.NomeTamanho,
                    $"Nome do tipo de documento deve ter entre {NomeMinLength} e {NomeMaxLength} caracteres.")
                : null;

    private void ConferirDescricao()
    {
        if (Opcional(declaracao.Descricao)?.Length > DescricaoMaxLength)
        {
            Recusar(
                "descricao",
                TipoDocumentoErrorCodes.DescricaoTamanho,
                $"Descrição do tipo de documento deve ter no máximo {DescricaoMaxLength} caracteres.");
        }
    }

    // A categoria é o código de um cadastro, não um token de vocabulário fechado: aqui só a
    // forma é conhecida. Se existe categoria viva com este código é pergunta para a gravação,
    // que consulta o cadastro (ADR-0125).
    private void ConferirCategoria()
    {
        string? categoria = string.IsNullOrWhiteSpace(declaracao.Categoria)
            ? null
            : declaracao.Categoria;
        _categoria = Conferido("categoria", categoria, RecusaDaCategoria(categoria));
    }

    private static DomainError? RecusaDaCategoria(string? categoria) =>
        categoria is null
            ? new(TipoDocumentoErrorCodes.CategoriaObrigatoria, "Categoria do tipo de documento é obrigatória.")
            : !CodigoCategoriaDocumento.EhValido(categoria)
                ? new(
                    TipoDocumentoErrorCodes.CategoriaFormatoInvalido,
                    "Categoria do tipo de documento deve ser um código que inicia com letra maiúscula "
                    + $"e contém apenas letras maiúsculas, dígitos e sublinhado, com no máximo {TamanhosMaximosDosDocumentos.CodigoDaCategoria} caracteres "
                    + "(ex.: RENDA, DOCUMENTO_PROCESSUAL).")
                : null;

    private void ConferirFormatosAceitos()
    {
        if (declaracao.FormatosAceitos is null)
        {
            Recusar("formatosAceitos", TipoDocumentoErrorCodes.FormatosAceitosObrigatorios, "Informe os formatos aceitos.");
            return;
        }

        (IReadOnlyList<FormatoDoTipoDeDocumento> formatos, IReadOnlyList<FieldError> recusas) = FormatosDoTipoDeDocumento.Ler(declaracao.FormatosAceitos);
        _formatos = formatos;
        _erros.AddRange(recusas.Select(static recusa => recusa.NoCaminhoDe("formatosAceitos")));
        if (FormatosDoTipoDeDocumento.EhTipoDeFoto(_codigo?.Valor) && formatos.Any(static formato => formato is not (FormatoDoTipoDeDocumento.Jpeg or FormatoDoTipoDeDocumento.Png)))
        {
            Recusar("formatosAceitos", TipoDocumentoErrorCodes.FormatosAceitosInvalidos, "Uma foto aceita somente JPEG ou PNG.");
        }
    }

    private void ConferirTamanhoMaximo()
    {
        if (declaracao.TamanhoMaximoBytes is null)
        {
            Recusar("tamanhoMaximoBytes", TipoDocumentoErrorCodes.TamanhoMaximoObrigatorio, "Informe o tamanho máximo do arquivo.");
        }
        else if (declaracao.TamanhoMaximoBytes.Value <= 0)
        {
            Recusar("tamanhoMaximoBytes", TipoDocumentoErrorCodes.TamanhoMaximoInvalido, "O tamanho máximo deve ser maior que zero.");
        }
        else if (LimiteDoTamanhoDoArquivo.Recusa(declaracao.TamanhoMaximoBytes.Value) is { } mensagem)
        {
            Recusar("tamanhoMaximoBytes", TipoDocumentoErrorCodes.TamanhoMaximoInvalido, mensagem);
        }
    }

    // Vocabulário, limite da finalidade e coerência entre classificação e hipótese são os do
    // dado do candidato (ProtecaoDeDados): o tipo só dá o código de cada recusa.
    private Result<ProtecaoDeDados> ConferirProtecao()
    {
        Result<ProtecaoDeDados> protecao = ProtecaoDeDados.Validar(
            declaracao.ClassificacaoProtecao,
            declaracao.FinalidadeTratamento,
            declaracao.HipoteseLegal,
            RecusasDaProtecaoDoTipo);
        _erros.AddRange(protecao.Errors);
        return protecao;
    }

    private string? Conferido(string campo, string? valor, DomainError? recusa)
    {
        if (recusa is null)
        {
            return valor;
        }

        _erros.Add(new(campo, recusa));
        return null;
    }

    private void Recusar(string campo, string codigo, string mensagem) =>
        _erros.Add(new(campo, new DomainError(codigo, mensagem)));

    private static string? Opcional(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    private static readonly RecusasDaProtecao RecusasDaProtecaoDoTipo = new(
        "do tipo de documento",
        TipoDocumentoErrorCodes.ProtecaoObrigatoria,
        TipoDocumentoErrorCodes.ClassificacaoProtecaoInvalida,
        TipoDocumentoErrorCodes.ProtecaoObrigatoria,
        TipoDocumentoErrorCodes.FinalidadeTratamentoTamanho,
        TipoDocumentoErrorCodes.ProtecaoObrigatoria,
        TipoDocumentoErrorCodes.HipoteseLegalInvalida,
        TipoDocumentoErrorCodes.HipoteseLegalIncompativelComClassificacao);
}
