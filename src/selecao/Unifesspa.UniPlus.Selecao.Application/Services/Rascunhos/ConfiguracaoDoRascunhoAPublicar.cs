namespace Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Forma, a partir do documento do rascunho, o processo que poderá ser cadastrado ou publicado: lê o documento e os cadastros que ele cita no instante
/// que o comando já leu, confere que a unidade que o documento cita é a unidade da linha do rascunho e faz o processo nascer em
/// memória com a configuração lida. Não trava e não lê o rascunho: quem chama o entrega pronto, sob a trava quando o objetivo é
/// publicar e sem trava quando é só avaliar. O processo nunca entra no contexto do banco aqui.
/// </summary>
public sealed class ConfiguracaoDoRascunhoAPublicar(LeituraDaConfiguracaoDoDocumento leitura, UnidadeDoDocumentoDoRascunho unidades)
{
    private static readonly DomainError UnidadeDiferenteDaDoRascunho = new(
        ProcessoSeletivoErrorCodes.UnidadeAdministradoraNaoEncontrada,
        "A unidade administradora citada na identificação não é a unidade a que o rascunho pertence.");

    internal async Task<Result<ConfiguracaoDoRascunho>> MontarAsync(
        RascunhoDeProcessoSeletivo rascunho, InstanteDoComando instante, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rascunho);

        Result<ConfiguracaoLida> lida = await leitura
            .LerAsync(JsonNode.Parse(rascunho.Documento)!.AsObject(), VersaoConfiguracao.NumeroDaAbertura, instante, cancellationToken)
            .ConfigureAwait(false);

        return lida.IsFailure
            ? Result<ConfiguracaoDoRascunho>.ValidationFailure(lida.Errors)
            : Result<ConfiguracaoDoRascunho>.Success(Nascer(rascunho, instante, await ComAUnidadeConferidaAsync(rascunho, lida.Value!, cancellationToken).ConfigureAwait(false)));
    }

    private static ConfiguracaoDoRascunho Nascer(RascunhoDeProcessoSeletivo rascunho, InstanteDoComando instante, ConfiguracaoLida lida)
    {
        ProcessoSeletivo processo = ProcessoSeletivo.NascerDoDocumentoDoRascunho(rascunho.Id, rascunho.UnidadeAdministradoraOrigemId, lida.Configuracao);

        return new(processo, lida, new PrimeiraPublicacaoDoRascunho(instante, lida.Configuracao.Origem, lida.MotivosEscolhidos, lida.Configuracao.Coleta.OpcoesDosDados, DeclaracoesDoDocumentoLidas.De(JsonNode.Parse(rascunho.Documento)!.AsObject()).Vagas?.Preenchimento));
    }

    // A unidade ausente ou que o cadastro não resolveu já é causa da leitura; só a unidade resolvida e diferente da da linha ganha a causa daqui.
    private async Task<ConfiguracaoLida> ComAUnidadeConferidaAsync(
        RascunhoDeProcessoSeletivo rascunho, ConfiguracaoLida lida, CancellationToken cancellationToken)
    {
        string? codigo = lida.Configuracao.Identidade.UnidadeAdministradora?.Codigo;
        if (codigo is null)
        {
            return lida;
        }

        UnidadeView? citada = await unidades.ResolverAsync(codigo, cancellationToken).ConfigureAwait(false);

        return citada?.Id == rascunho.UnidadeAdministradoraOrigemId
            ? lida
            : lida with { Configuracao = ComAUnidadeRecusada(lida.Configuracao) };
    }

    private static ConfiguracaoDeclarada ComAUnidadeRecusada(ConfiguracaoDeclarada configuracao) =>
        configuracao.ComOrigemDoDocumento(configuracao.Origem.ComParteRecusadaNaIdentificacao(
            IdentidadeDoProcessoDeclarada.CampoDaUnidadeAdministradora, UnidadeDiferenteDaDoRascunho));
}
