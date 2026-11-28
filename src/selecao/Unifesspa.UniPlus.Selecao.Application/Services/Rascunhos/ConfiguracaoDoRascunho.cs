namespace Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;

using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>
/// O que o documento de um rascunho dá de si como processo a publicar, montado num instante só e sem tocar no banco.
/// </summary>
/// <param name="Processo">O processo que nasce em memória com a configuração do documento; nunca é anexado ao contexto do banco aqui.</param>
/// <param name="Lida">A configuração lida do documento, com as partes que a leitura recusou e os motivos escolhidos.</param>
/// <param name="Origem">A primeira publicação a partir do rascunho: o instante, a posição enviada de cada parte e os motivos do documento.</param>
internal sealed record ConfiguracaoDoRascunho(ProcessoSeletivo Processo, ConfiguracaoLida Lida, PrimeiraPublicacaoDoRascunho Origem);
