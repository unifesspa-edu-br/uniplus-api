namespace Unifesspa.UniPlus.Ingresso.Domain.Entities;

using Enums;

using Unifesspa.UniPlus.Kernel.Domain.Entities;

using ValueObjects;

public sealed class Chamada : SoftDeletableEntity
{
    public Guid EditalId { get; private set; }
    public int Numero { get; private set; }
    public StatusChamada Status { get; private set; }
    public DateTimeOffset DataPublicacao { get; private set; }
    public DateTimeOffset PrazoManifestacao { get; private set; }

    private readonly List<Convocacao> _convocacoes = [];
    public IReadOnlyCollection<Convocacao> Convocacoes => _convocacoes.AsReadOnly();

    private Chamada() { }

    public static Chamada Criar(Guid editalId, int numero, DateTimeOffset dataPublicacao, DateTimeOffset prazoManifestacao)
    {
        return new Chamada
        {
            EditalId = editalId,
            Numero = numero,
            Status = StatusChamada.Agendada,
            DataPublicacao = dataPublicacao,
            PrazoManifestacao = prazoManifestacao
        };
    }

    public Convocacao Convocar(Guid inscricaoId, Guid candidatoId, ProtocoloConvocacao protocolo, int posicao, GrupoDeVagasDeOrigem grupoDeVagasDeOrigem, TimeProvider clock)
    {
        if (_convocacoes.Any(item => item.InscricaoId == inscricaoId && !item.IsDeleted))
        {
            throw new InvalidOperationException("A inscrição já foi convocada nesta chamada.");
        }

        Convocacao convocacao = Convocacao.Criar(Id, inscricaoId, candidatoId, protocolo, posicao, grupoDeVagasDeOrigem, clock);
        _convocacoes.Add(convocacao);
        return convocacao;
    }

    public void Iniciar() => Status = StatusChamada.EmAndamento;

    public void Concluir() => Status = StatusChamada.Concluida;
}
