namespace Unifesspa.UniPlus.Ingresso.Domain.Entities;

using Enums;

using Errors;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;

using ValueObjects;

public sealed class Chamada : SoftDeletableEntity, IAuditableEntity
{
    public Guid ProcessoSeletivoId { get; private set; }
    public ChaveLocal FaseChave { get; private set; }
    public Guid VersaoConfiguracaoId { get; private set; }
    public int Numero { get; private set; }
    public StatusChamada Status { get; private set; }
    public DateTimeOffset DataPublicacao { get; private set; }
    public PeriodoDeEnvio PeriodoDeEnvio { get; private set; } = null!;
    public string? CreatedBy { get; private set; }
    public string? UpdatedBy { get; private set; }

    private readonly List<Convocacao> _convocacoes = [];
    public IReadOnlyCollection<Convocacao> Convocacoes => _convocacoes.AsReadOnly();

    private Chamada() { }

    private Chamada(
        Guid processoSeletivoId,
        ChaveLocal faseChave,
        Guid versaoConfiguracaoId,
        int numero,
        PeriodoDeEnvio periodoDeEnvio,
        DateTimeOffset dataPublicacao)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(processoSeletivoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(versaoConfiguracaoId, Guid.Empty);
        ArgumentException.ThrowIfNullOrEmpty(faseChave.Valor, nameof(faseChave));

        ProcessoSeletivoId = processoSeletivoId;
        FaseChave = faseChave;
        VersaoConfiguracaoId = versaoConfiguracaoId;
        Numero = numero;
        Status = StatusChamada.Agendada;
        DataPublicacao = dataPublicacao;
        PeriodoDeEnvio = periodoDeEnvio.ParaNovoDono();
    }

    public static Result<Chamada> Criar(
        Guid processoSeletivoId,
        ChaveLocal faseChave,
        Guid versaoConfiguracaoId,
        int numero,
        PeriodoDeEnvio periodoDeEnvio,
        DateTimeOffset dataPublicacao)
    {
        ArgumentNullException.ThrowIfNull(periodoDeEnvio);
        DateTimeOffset publicacao = dataPublicacao.ToUniversalTime().TruncadoEmMicrossegundos();

        return periodoDeEnvio.Fim > publicacao
            ? Result<Chamada>.Success(new Chamada(processoSeletivoId, faseChave, versaoConfiguracaoId, numero, periodoDeEnvio, publicacao))
            : Result<Chamada>.Failure(new DomainError(
                ChamadaErrorCodes.PeriodoInvalido, "O fim do período de envio precisa ser posterior à publicação da chamada."));
    }

    public Result<Convocacao> Convocar(Guid inscricaoId, int posicao, GrupoDeVagasDeOrigem grupoDeVagasDeOrigem)
    {
        if (_convocacoes.Any(item => item.InscricaoId == inscricaoId && !item.IsDeleted))
        {
            return Result<Convocacao>.Failure(new DomainError(
                ConvocacaoErrorCodes.InscricaoRepetida, "Cada inscrição aparece uma só vez na chamada."));
        }

        ProtocoloConvocacao protocolo = ProtocoloConvocacao.Gerar(Id, Numero, _convocacoes.Count + 1, DataPublicacao);
        Convocacao convocacao = Convocacao.Criar(Id, inscricaoId, protocolo, posicao, grupoDeVagasDeOrigem);
        _convocacoes.Add(convocacao);
        return Result<Convocacao>.Success(convocacao);
    }

    public void Iniciar() => Status = StatusChamada.EmAndamento;

    public void Concluir() => Status = StatusChamada.Concluida;
}
