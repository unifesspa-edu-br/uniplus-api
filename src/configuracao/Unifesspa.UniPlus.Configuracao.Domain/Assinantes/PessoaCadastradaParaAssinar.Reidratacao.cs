namespace Unifesspa.UniPlus.Configuracao.Domain.Assinantes;

public sealed partial class PessoaCadastradaParaAssinar
{
    /// <summary>Reconstrói o estado gravado, sem conferir de novo as regras de transição.</summary>
    public static PessoaCadastradaParaAssinar Reidratar(PessoaCadastradaGravada gravada)
    {
        ArgumentNullException.ThrowIfNull(gravada);
        PessoaCadastradaParaAssinar pessoa = Gravada(gravada);
        pessoa.ReaplicarCarimbos(gravada.Carimbos);
        return pessoa;
    }

    private static PessoaCadastradaParaAssinar Gravada(PessoaCadastradaGravada gravada) =>
        new()
        {
            Id = gravada.Id,
            Nome = gravada.Nome,
            Cpf = gravada.Cpf,
            Email = gravada.Email,
            Telefone = gravada.Telefone,
            UnidadeId = gravada.UnidadeId,
            Situacao = gravada.Situacao,
            ReferenciaDoConvite = gravada.ReferenciaDoConvite,
            Aceite = gravada.Aceite,
            VersaoDoCadastro = gravada.VersaoDoCadastro,
            AvisoDeAceiteEmAberto = gravada.AvisoDeAceiteEmAberto,
        };

    private void ReaplicarCarimbos(CarimbosDaPessoaGravada carimbos)
    {
        CreatedAt = carimbos.CriadaEm;
        UpdatedAt = carimbos.AtualizadaEm;
        CreatedBy = carimbos.CriadaPor;
        UpdatedBy = carimbos.AtualizadaPor;
        if (carimbos.RemovidaEm is { } removidaEm)
        {
            MarkAsDeleted(carimbos.RemovidaPor ?? string.Empty, removidaEm);
        }
    }
}
