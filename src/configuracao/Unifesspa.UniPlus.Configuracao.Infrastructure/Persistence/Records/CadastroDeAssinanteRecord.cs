namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Records;

using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;

/// <summary>
/// Modelo de persistência de <see cref="Domain.Assinantes.PessoaCadastradaParaAssinar"/> (ADR-0121, Opção C): o EF Core
/// materializa só este tipo, com CPF, e-mail e telefone em bytes cifrados. A tradução de e para o domínio, com a cifra
/// assíncrona, é do repositório. A situação e o aceite ficam em colunas simples, sem texto de dado pessoal.
/// </summary>
public sealed class CadastroDeAssinanteRecord : SoftDeletableEntity, IAuditableEntity
{
    public CadastroDeAssinanteRecord(Guid id)
    {
        Id = id;
    }

    public string Nome { get; set; } = null!;

    public byte[] CpfCifrado { get; set; } = null!;

    public byte[] CpfIndiceCego { get; set; } = null!;

    public byte[] EmailCifrado { get; set; } = null!;

    public byte[] TelefoneCifrado { get; set; } = null!;

    public Guid UnidadeId { get; set; }

    /// <summary>1 ativa, 2 inativa.</summary>
    public short Situacao { get; set; }

    public Guid ReferenciaDoConvite { get; set; }

    public int RevisaoDoAceite { get; set; }

    public int RevisaoConfirmada { get; set; }

    public DateTimeOffset? PrimeiroAceiteEm { get; set; }

    public DateTimeOffset? UltimoAceiteEm { get; set; }

    public string? ContaEmissor { get; set; }

    public string? ContaCodigo { get; set; }

    /// <summary>O último pedido de e-mail do convite ainda em aberto.</summary>
    public Guid? AvisoDeAceiteId { get; set; }

    public int VersaoDoCadastro { get; set; }

    public string? CreatedBy { get; private set; }

    public string? UpdatedBy { get; private set; }

    /// <summary>O aceite do papel como está gravado, sem decifrar nada.</summary>
    public AceiteDoPapelDeAssinante ParaAceite() =>
        AceiteDoPapelDeAssinante.Reidratar(RevisaoDoAceite, RevisaoConfirmada, PrimeiroAceiteEm, UltimoAceiteEm, ContaEmissor, ContaCodigo);
}
