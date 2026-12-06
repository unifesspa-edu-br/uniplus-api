namespace Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class ArquivoDoModeloDeDocumento : EntityBase, IArquivoEnviado, IFilhoDeAgregado
{
    public const long TamanhoMaximoBytes = 10 * 1024 * 1024;
    private ModeloDeDocumento? _modelo;
    public Guid ModeloDeDocumentoId { get; private set; }
    public FormatoDoArquivoDoModelo Formato { get; private set; }
    public SituacaoDoArquivoDoModelo Situacao { get; private set; }
    public string NomeArquivo { get; private set; } = string.Empty;
    public string ObjectKey { get; private set; } = string.Empty;
    public string? ObjectKeyConfirmado { get; private set; }
    public DateTimeOffset ExpiraEm { get; private set; }
    public long? TamanhoBytes { get; private set; }
    public string? HashSha256 { get; private set; }
    public string? ETag { get; private set; }
    public MotivoDeRecusaDoArquivo? MotivoDaRecusa { get; private set; }
    public DateTimeOffset? ConfirmadoEm { get; private set; }
    public DateTimeOffset? RetiradoEm { get; private set; }
    public DateTimeOffset? CopiadoAoAcervoEm { get; private set; }
    public bool CopiaPendente => Situacao == SituacaoDoArquivoDoModelo.Confirmado && CopiadoAoAcervoEm is null;
    public string ChaveNoAcervoPublico => $"configuracao/modelos-documento/{ModeloDeDocumentoId:D}/arquivos/{Id:D}/{HashSha256}.{Extensao}";
    public string Extensao => FormatosDeArquivo.Extensao(FormatosDoArquivoDoModelo.ParaFormatoDeArquivo(Formato));
    public string TipoDeMidia => FormatosDeArquivo.TipoDeMidia(FormatosDoArquivoDoModelo.ParaFormatoDeArquivo(Formato));
    public string ChaveDaCopiaGravada => $"configuracao/modelos-de-documento/{ModeloDeDocumentoId:D}/{Id:D}/confirmado.{Extensao}";
    string IArquivoEnviado.ChaveDefinitivaPrevista => ChaveDaCopiaGravada;
    FormatoDeArquivo IArquivoEnviado.FormatoDoConteudo => FormatosDoArquivoDoModelo.ParaFormatoDeArquivo(Formato);
    long IArquivoEnviado.TamanhoMaximoBytes => TamanhoMaximoBytes;
    public string? Mensagem => Situacao switch
    {
        SituacaoDoArquivoDoModelo.EmVerificacao => MensagensDaVerificacaoDoArquivo.EmVerificacao,
        SituacaoDoArquivoDoModelo.ReenvioNecessario => MensagensDaVerificacaoDoArquivo.ReenvioNecessario,
        SituacaoDoArquivoDoModelo.Recusado => MensagensDaVerificacaoDoArquivo.DaRecusa(MotivoDaRecusa, Formato.Codigo(), TamanhoMaximoBytes),
        _ => null,
    };
    Type IFilhoDeAgregado.TipoDoDono => typeof(ModeloDeDocumento);
    Guid IFilhoDeAgregado.DonoId => ModeloDeDocumentoId;
    private ArquivoDoModeloDeDocumento() { }

    internal static Result<ArquivoDoModeloDeDocumento> Iniciar(Guid modeloId, string? token, string? nomeArquivo, TimeProvider clock, TimeSpan ttl)
    {
        bool valido = CatalogoDe<FormatoDoArquivoDoModelo>.TentarObter(token, out FormatoDoArquivoDoModelo formato);
        string extensao = valido ? FormatosDeArquivo.Extensao(FormatosDoArquivoDoModelo.ParaFormatoDeArquivo(formato)) : string.Empty;
        string? nome = NomeDeArquivoEnviado.Normalizar(nomeArquivo, extensao);
        List<FieldError> erros = Recusas(valido, nome);
        if (erros.Count > 0) return Result<ArquivoDoModeloDeDocumento>.ValidationFailure(erros);
        ArquivoDoModeloDeDocumento arquivo = new() { ModeloDeDocumentoId = modeloId, Formato = formato, NomeArquivo = nome!, Situacao = SituacaoDoArquivoDoModelo.Pendente, ExpiraEm = (clock.GetUtcNow() + ttl).TruncadoEmMicrossegundos() };
        arquivo.ObjectKey = $"configuracao/modelos-de-documento/{modeloId:D}/{arquivo.Id:D}.{arquivo.Extensao}";
        return Result<ArquivoDoModeloDeDocumento>.Success(arquivo);
    }

    private static List<FieldError> Recusas(bool valido, string? nome)
    {
        List<FieldError> erros = [];
        if (!valido) erros.Add(new("formato", new(ModeloDeDocumentoDoCadastroErrorCodes.FormatoNaoAceito, "Os formatos aceitos são PDF, DOCX, XLSX, ODT e ODS.")));
        if (nome is null)
            erros.Add(new("nomeArquivo", new(ModeloDeDocumentoDoCadastroErrorCodes.NomeArquivoInvalido,
                $"O nome do arquivo está vazio, tem mais de {NomeDeArquivoEnviado.TamanhoMaximo} caracteres contando a extensão " +
                "ou contém sinais não aceitos, como barra (/), barra invertida (\\) e aspas (\"), " +
                "ou caracteres de comando que não aparecem na tela, como quebra de linha e tabulação.")));
        return erros;
    }

    public Result ValidarConteudo(long tamanhoBytes, string contentType, byte[] conteudo)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        if (tamanhoBytes > TamanhoMaximoBytes) return Result.Failure(new(ModeloDeDocumentoDoCadastroErrorCodes.TamanhoExcedido, "O arquivo passa de 10 MB."));
        if (!string.Equals(contentType, TipoDeMidia, StringComparison.OrdinalIgnoreCase)) return ConteudoDiverge();
        return ConteudoDoArquivo.Conferir(FormatosDoArquivoDoModelo.ParaFormatoDeArquivo(Formato), conteudo) switch
        {
            VeredictoDoConteudo.Valido => Result.Success(),
            VeredictoDoConteudo.ContemMacro => Result.Failure(new(ModeloDeDocumentoDoCadastroErrorCodes.ContemMacro, "O arquivo contém macro.")),
            _ => ConteudoDiverge(),
        };
    }

    Result IArquivoEnviado.Confirmar(long tamanhoBytes, string hashSha256, TimeProvider clock) =>
        _modelo?.RegistrarConfirmacao(this, tamanhoBytes, hashSha256, clock) ?? Result.Failure(ModeloDeDocumento.StatusInvalido);

    internal void Vincular(ModeloDeDocumento modelo) => _modelo = modelo;
    internal void RegistrarConfirmacao(long tamanhoBytes, string hashSha256, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentException.ThrowIfNullOrWhiteSpace(hashSha256);
        TamanhoBytes = tamanhoBytes;
        HashSha256 = hashSha256;
        ConfirmadoEm = clock.GetUtcNow().TruncadoEmMicrossegundos();
        ObjectKeyConfirmado = ChaveDaCopiaGravada;
        Situacao = SituacaoDoArquivoDoModelo.Confirmado;
    }

    internal void EnviarParaVerificacao(string etag)
    {
        ETag = etag;
        Situacao = SituacaoDoArquivoDoModelo.EmVerificacao;
    }

    internal bool RegistrarVerificado(long tamanhoBytes, string hashSha256, DateTimeOffset confirmadoEm, string chaveDefinitiva)
    {
        if (Situacao != SituacaoDoArquivoDoModelo.EmVerificacao) return false;
        DadosDoArquivoVerificado.Conferir(tamanhoBytes, TamanhoMaximoBytes, hashSha256, chaveDefinitiva, ChaveDaCopiaGravada);
        TamanhoBytes = tamanhoBytes;
        HashSha256 = hashSha256;
        ConfirmadoEm = confirmadoEm.TruncadoEmMicrossegundos();
        ObjectKeyConfirmado = chaveDefinitiva;
        Situacao = SituacaoDoArquivoDoModelo.Confirmado;
        return true;
    }

    internal bool RegistrarRecusa(MotivoDeRecusaDoArquivo motivo)
    {
        if (Situacao != SituacaoDoArquivoDoModelo.EmVerificacao || !Enum.IsDefined(motivo)) return false;
        MotivoDaRecusa = motivo;
        Situacao = SituacaoDoArquivoDoModelo.Recusado;
        return true;
    }

    internal bool RegistrarReenvioNecessario()
    {
        if (Situacao != SituacaoDoArquivoDoModelo.EmVerificacao) return false;
        Situacao = SituacaoDoArquivoDoModelo.ReenvioNecessario;
        return true;
    }

    internal void Retirar(TimeProvider clock)
    {
        RetiradoEm = clock.GetUtcNow().TruncadoEmMicrossegundos();
        Situacao = SituacaoDoArquivoDoModelo.Retirado;
    }

    private static Result ConteudoDiverge() => Result.Failure(new(ModeloDeDocumentoDoCadastroErrorCodes.ConteudoDivergeDoFormato, "O conteúdo do arquivo não corresponde ao formato informado. Confira o arquivo e o formato escolhido."));
}
