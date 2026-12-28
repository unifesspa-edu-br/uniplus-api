namespace Unifesspa.UniPlus.Verificador.Armazenamento;

using Unifesspa.UniPlus.Verificador.Contratos;

/// <summary>O armazenamento onde estão os arquivos de cada destino.</summary>
public interface IArmazenamentoPorDestino
{
    IArmazenamentoDeArquivos De(DestinoDoResultado destino);
}
