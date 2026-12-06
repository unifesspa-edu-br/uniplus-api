namespace Unifesspa.UniPlus.Configuracao.Application.Mappings;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

public static class ModeloDeDocumentoMapping
{
    public static ModeloDeDocumentoDoCadastroDto ToDto(this ModeloDeDocumento modelo, TipoDocumento tipo)
    {
        ArgumentNullException.ThrowIfNull(modelo);
        ArgumentNullException.ThrowIfNull(tipo);
        return new(modelo.Id, modelo.Nome, modelo.Descricao, new(tipo.Id, tipo.Codigo.Valor, tipo.Nome),
            CodigoComRotulo<SituacaoDoModeloDeDocumento>.De(modelo.Situacao),
            [.. modelo.Arquivos.Where(a => a.Situacao is not (SituacaoDoArquivoDoModelo.Pendente or SituacaoDoArquivoDoModelo.Retirado)).Select(Arquivo)], modelo.UpdatedAt);
    }

    public static ArquivoDoModeloDto Arquivo(ArquivoDoModeloDeDocumento arquivo)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        return new(arquivo.Id, CodigoComRotulo<FormatoDoArquivoDoModelo>.De(arquivo.Formato),
            arquivo.NomeArquivo, arquivo.TamanhoBytes, arquivo.ConfirmadoEm)
        {
            Situacao = CodigoComRotulo<SituacaoDoArquivoDoModelo>.De(arquivo.Situacao),
            MotivoDaRecusa = arquivo.MotivoDaRecusa?.Codigo(),
            Mensagem = arquivo.Mensagem,
        };
    }
}
