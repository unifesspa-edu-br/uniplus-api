namespace Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento.Eventos;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class ModeloDeDocumento : EntityBase, IAuditableEntity
{
    private readonly List<ArquivoDoModeloDeDocumento> _arquivos = [];
    public string Nome { get; private set; } = string.Empty;
    public string? Descricao { get; private set; }
    public Guid TipoDeDocumentoId { get; private set; }
    public SituacaoDoModeloDeDocumento Situacao { get; private set; } = SituacaoDoModeloDeDocumento.Inativo;
    public IReadOnlyList<ArquivoDoModeloDeDocumento> Arquivos => _arquivos.AsReadOnly();
    public string? CreatedBy { get; private set; }
    public string? UpdatedBy { get; private set; }

    private ModeloDeDocumento() { }

    public static Result<ModeloDeDocumento> Cadastrar(DeclaracaoDoModeloDeDocumento declaracao)
    {
        ArgumentNullException.ThrowIfNull(declaracao);
        IReadOnlyList<FieldError> erros = declaracao.Recusas();
        if (erros.Count > 0) return Result<ModeloDeDocumento>.ValidationFailure(erros);
        ModeloDeDocumento modelo = new();
        modelo.Aplicar(declaracao);
        return Result<ModeloDeDocumento>.Success(modelo);
    }

    public Result Alterar(DeclaracaoDoModeloDeDocumento declaracao)
    {
        ArgumentNullException.ThrowIfNull(declaracao);
        List<FieldError> erros = [.. declaracao.Recusas()];
        if (Situacao == SituacaoDoModeloDeDocumento.Ativo && declaracao.TipoDeDocumentoId is { } tipo && tipo != Guid.Empty && tipo != TipoDeDocumentoId)
            erros.Add(new("tipoDeDocumentoId", Erro(ModeloDeDocumentoDoCadastroErrorCodes.TipoDeModeloAtivoNaoMuda, "O tipo de documento só pode mudar com o modelo inativo. Inative o modelo antes.")));
        if (erros.Count > 0) return Result.ValidationFailure(erros);
        Aplicar(declaracao);
        return Result.Success();
    }

    public Result Ativar(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (Situacao == SituacaoDoModeloDeDocumento.Ativo) return Result.Success();
        if (!_arquivos.Any(a => a.Situacao == SituacaoDoArquivoDoModelo.Confirmado))
            return Result.Failure(Erro(ModeloDeDocumentoDoCadastroErrorCodes.SemArquivoConfirmado, "Para ativar o modelo, envie e confirme ao menos um arquivo."));
        Situacao = SituacaoDoModeloDeDocumento.Ativo;
        SolicitarCopiaDosArquivosPendentes(clock);
        return Result.Success();
    }

    public void SolicitarCopiaDosArquivosPendentes(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        foreach (ArquivoDoModeloDeDocumento arquivo in _arquivos) SolicitarCopia(arquivo, clock);
    }

    public void Inativar() => Situacao = SituacaoDoModeloDeDocumento.Inativo;

    public Result<ArquivoDoModeloDeDocumento> IniciarEnvio(string? formato, string? nomeArquivo, TimeProvider clock, TimeSpan ttl)
    {
        ArgumentNullException.ThrowIfNull(clock);
        Result<ArquivoDoModeloDeDocumento> arquivo = ArquivoDoModeloDeDocumento.Iniciar(Id, formato, nomeArquivo, clock, ttl);
        if (arquivo.IsFailure) return arquivo;
        if (FormatoOcupado(arquivo.Value!.Formato)) return Result<ArquivoDoModeloDeDocumento>.Failure(FormatoJaExiste);
        _arquivos.Add(arquivo.Value);
        return arquivo;
    }

    public Result<IArquivoEnviado> PrepararConfirmacao(ArquivoDoModeloDeDocumento arquivo)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        Result recusa = ConferirConfirmacao(arquivo);
        if (recusa.IsFailure) return Result<IArquivoEnviado>.ValidationFailure(recusa.Errors);
        arquivo.Vincular(this);
        return Result<IArquivoEnviado>.Success(arquivo);
    }

    public Result RegistrarConfirmacao(ArquivoDoModeloDeDocumento arquivo, long tamanhoBytes, string hashSha256, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        Result recusa = ConferirConfirmacao(arquivo);
        if (recusa.IsFailure) return recusa;
        arquivo.RegistrarConfirmacao(tamanhoBytes, hashSha256, clock);
        SolicitarCopia(arquivo, clock);
        return Result.Success();
    }

    public Result EnviarParaVerificacao(ArquivoDoModeloDeDocumento arquivo, string? etag)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        List<FieldError> erros = [];
        string? normalizado = ETagDoArmazenamento.Normalizar(etag);
        if (normalizado is null) erros.Add(new("etag", Erro(CodigosDeValidacao.Formato, "Informe um ETag válido com até 200 caracteres.")));
        Result recusa = ConferirConfirmacao(arquivo);
        if (recusa.IsFailure) erros.AddRange(recusa.Errors);
        if (erros.Count > 0) return Result.ValidationFailure(erros);
        arquivo.EnviarParaVerificacao(normalizado!);
        return Result.Success();
    }

    public bool RegistrarResultadoDaVerificacao(Guid arquivoId, long tamanhoBytes, string hashSha256, DateTimeOffset confirmadoEm, string chaveDefinitiva) =>
        _arquivos.Find(a => a.Id == arquivoId)?.RegistrarVerificado(tamanhoBytes, hashSha256, confirmadoEm, chaveDefinitiva) ?? false;

    public bool RegistrarResultadoDaVerificacao(Guid arquivoId, MotivoDeRecusaDoArquivo motivo) =>
        _arquivos.Find(a => a.Id == arquivoId)?.RegistrarRecusa(motivo) ?? false;

    public bool RegistrarResultadoDaVerificacao(Guid arquivoId) =>
        _arquivos.Find(a => a.Id == arquivoId)?.RegistrarReenvioNecessario() ?? false;

    public Result Retirar(ArquivoDoModeloDeDocumento arquivo, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        ArgumentNullException.ThrowIfNull(clock);
        if (!_arquivos.Contains(arquivo) || arquivo.Situacao != SituacaoDoArquivoDoModelo.Confirmado) return Result.Failure(StatusInvalido);
        if (Situacao == SituacaoDoModeloDeDocumento.Ativo && _arquivos.Count(a => a.Situacao == SituacaoDoArquivoDoModelo.Confirmado) == 1)
            return Result.Failure(Erro(ModeloDeDocumentoDoCadastroErrorCodes.UltimoArquivoDeModeloAtivo, "Não é possível retirar o último arquivo de um modelo ativo. Acrescente antes um arquivo de outro formato e só então retire este; ou ative outro modelo do mesmo tipo, que inativa o anterior sozinho; ou inative este modelo."));
        arquivo.Retirar(clock);
        return Result.Success();
    }

    private void SolicitarCopia(ArquivoDoModeloDeDocumento arquivo, TimeProvider clock)
    {
        if (Situacao == SituacaoDoModeloDeDocumento.Ativo && arquivo.CopiaPendente)
            AddDomainEvent(new CopiaDoArquivoDoModeloSolicitadaEvent(Id, arquivo.Id, clock.GetUtcNow()));
    }

    private Result ConferirConfirmacao(ArquivoDoModeloDeDocumento arquivo)
    {
        List<FieldError> erros = [];
        if (!_arquivos.Contains(arquivo) || arquivo.Situacao != SituacaoDoArquivoDoModelo.Pendente) erros.Add(new(null, StatusInvalido));
        if (FormatoOcupado(arquivo.Formato)) erros.Add(new(null, FormatoJaExiste));
        return erros.Count > 0 ? Result.ValidationFailure(erros) : Result.Success();
    }

    private bool FormatoOcupado(FormatoDoArquivoDoModelo formato) => ArquivosDoModeloDeDocumento.FormatoOcupado(_arquivos, formato);
    private void Aplicar(DeclaracaoDoModeloDeDocumento d)
    {
        Nome = d.Nome!.Trim();
        Descricao = string.IsNullOrWhiteSpace(d.Descricao) ? null : d.Descricao.Trim();
        TipoDeDocumentoId = d.TipoDeDocumentoId!.Value;
    }

    internal static DomainError StatusInvalido { get; } = Erro(ModeloDeDocumentoDoCadastroErrorCodes.StatusInvalidoParaConfirmacao, "Só um envio pendente pode ser confirmado. Este já foi confirmado ou retirado.");
    private static DomainError FormatoJaExiste { get; } = Erro(ModeloDeDocumentoDoCadastroErrorCodes.FormatoJaExisteNoModelo, "Já existe arquivo neste formato confirmado ou em verificação.");
    private static DomainError Erro(string codigo, string mensagem) => new(codigo, mensagem);
}
