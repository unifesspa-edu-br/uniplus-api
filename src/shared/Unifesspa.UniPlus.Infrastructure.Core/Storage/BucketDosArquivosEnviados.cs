namespace Unifesspa.UniPlus.Infrastructure.Core.Storage;


/// <summary>
/// O bucket privado onde vivem os arquivos que o administrador envia ao processo — o pendente e a
/// cópia selada do confirmado. É dele que o acervo público copia.
/// </summary>
public static class BucketDosArquivosEnviados
{
    public static string De(StorageOptions opcoes)
    {
        ArgumentNullException.ThrowIfNull(opcoes);
        return opcoes.BucketName
            ?? throw new InvalidOperationException("Storage:BucketName não configurado — obrigatório para o envio de arquivos do processo seletivo.");
    }
}
