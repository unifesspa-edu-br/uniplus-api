namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O registro de que uma convocação foi a uma banca. Não se altera nem se exclui.</summary>
public sealed class EncaminhamentoDaConvocacao : IForensicEntity
{
    public Guid Id { get; private init; }
    public Guid ProcessoSeletivoId { get; private init; }
    public Guid VersaoConfiguracaoId { get; private init; }
    public Guid BancaId { get; private init; }
    public Guid ChamadaId { get; private init; }
    public Guid ConvocacaoId { get; private init; }
    public Guid InscricaoId { get; private init; }
    public string ModalidadeDeOrigemCodigo { get; private init; } = null!;
    public int Posicao { get; private init; }
    public DateTimeOffset EncaminhadaEm { get; private init; }

    private EncaminhamentoDaConvocacao() { }

    private EncaminhamentoDaConvocacao(ChamadaDosConvocados chamada, ConvocacaoDaChamada convocacao, Guid bancaId, DateTimeOffset encaminhadaEm)
    {
        Id = Guid.CreateVersion7();
        ProcessoSeletivoId = chamada.ProcessoSeletivoId;
        VersaoConfiguracaoId = chamada.VersaoConfiguracaoId;
        BancaId = bancaId;
        ChamadaId = chamada.Id;
        ConvocacaoId = convocacao.Id;
        InscricaoId = convocacao.InscricaoId;
        ModalidadeDeOrigemCodigo = convocacao.ModalidadeDeOrigem;
        Posicao = convocacao.Posicao;
        EncaminhadaEm = encaminhadaEm;
    }

    public static EncaminhamentoDaConvocacao Criar(ChamadaDosConvocados chamada, ConvocacaoDaChamada convocacao, Guid bancaId, DateTimeOffset encaminhadaEm)
    {
        ArgumentNullException.ThrowIfNull(chamada);
        ArgumentNullException.ThrowIfNull(convocacao);
        ExigirIdentificadores(chamada.Id, chamada.ProcessoSeletivoId, chamada.VersaoConfiguracaoId, convocacao.Id, convocacao.InscricaoId, bancaId);
        if (!FormatoDoCodigo.TemFormatoValido(convocacao.ModalidadeDeOrigem, ModalidadeDaConvocacaoCopiada.ComprimentoMaximoDoCodigo))
            throw new ArgumentException("O código da modalidade de origem é inválido.", nameof(convocacao));

        return new(chamada, convocacao, bancaId, encaminhadaEm);
    }

    private static void ExigirIdentificadores(params ReadOnlySpan<Guid> identificadores)
    {
        if (identificadores.Contains(Guid.Empty))
            throw new ArgumentException("Todo identificador do encaminhamento deve ser informado.", nameof(identificadores));
    }
}
