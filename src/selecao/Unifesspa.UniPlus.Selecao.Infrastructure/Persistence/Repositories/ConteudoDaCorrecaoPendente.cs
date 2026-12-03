namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Text.Json;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

internal sealed class ConteudoDaCorrecaoPendente(IUniPlusEncryptionService cifra)
{
    private static readonly JsonSerializerOptions Opcoes = CriarOpcoes();

    private static JsonSerializerOptions CriarOpcoes()
    {
        JsonSerializerOptions opcoes = new();
        opcoes.Converters.Add(new ConjuntoDeTextosJsonConverter());
        return OpcoesJsonDeDocumento.Criar(opcoes);
    }

    public async Task<byte[]> CifrarAsync(CorrecaoPendente correcao, CancellationToken cancellationToken)
    {
        byte[] plano = JsonSerializer.SerializeToUtf8Bytes(ConteudoGravado.De(correcao), Opcoes);
        return await cifra.EncryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm, plano, cancellationToken).ConfigureAwait(false);
    }

    public async Task<CorrecaoPendente> LerAsync(CorrecaoPendenteRecord registro, CancellationToken cancellationToken)
    {
        byte[] plano = await cifra.DecryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm, registro.ConteudoCifrado, cancellationToken).ConfigureAwait(false);
        ConteudoGravado conteudo = JsonSerializer.Deserialize<ConteudoGravado>(plano, Opcoes)
            ?? throw new InvalidOperationException("O conteúdo da correção pendente está vazio.");
        return CorrecaoPendente.Reidratar(registro.Id, registro.InscricaoId, registro.PreenchimentoId, conteudo.Formulario.Restaurar(), conteudo.ArquivosRetirados);
    }
}

internal sealed record ConteudoGravado(FormularioGravado Formulario, Guid[] ArquivosRetirados)
{
    public static ConteudoGravado De(CorrecaoPendente correcao) => new(FormularioGravado.De(correcao.Formulario), [.. correcao.ArquivosRetirados]);
}

internal sealed record FormularioGravado(
    Guid VersaoFormularioId, PreenchimentoGravado Preenchimento,
    IReadOnlyDictionary<string, JsonElement> Derivados,
    IReadOnlyDictionary<string, DefinicaoDaResposta> Definicoes,
    VinculosDosFormularios Vinculos)
{
    public static FormularioGravado De(FormularioDaInscricao formulario) => new(formulario.VersaoFormularioId,
        PreenchimentoGravado.De(formulario.Preenchimento),
        formulario.Derivados, formulario.DefinicoesDasRespostas, VinculosDosFormularios.De(formulario.FormulariosDasRespostas));

    public FormularioDaInscricao Restaurar() => FormularioDaInscricao.Reidratar(VersaoFormularioId,
        Preenchimento.Restaurar(), Derivados, Definicoes,
        FormulariosDasRespostas.Reidratar(Vinculos.Dados, Vinculos.Grupos, Vinculos.Fases, Vinculos.Retirados));
}

internal sealed record PreenchimentoGravado(Guid? Primeira, Guid? Segunda,
    IReadOnlyDictionary<string, JsonElement> Respostas,
    IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> Grupos, IReadOnlyList<AceiteDeTermo> Aceites, Guid? ListaDeEspera = null)
{
    public static PreenchimentoGravado De(PreenchimentoDoCandidato preenchimento) => new(preenchimento.Opcoes.Primeira,
        preenchimento.Opcoes.Segunda, preenchimento.Respostas, preenchimento.Grupos, preenchimento.Aceites, preenchimento.Opcoes.ListaDeEspera);

    public PreenchimentoDoCandidato Restaurar() => PreenchimentoDoCandidato.Criar(
        OpcoesDeCursoDaInscricao.Reidratar(Primeira, Segunda, ListaDeEspera), Respostas, Grupos, Aceites);
}

internal sealed record VinculosDosFormularios(IReadOnlyDictionary<string, string> Dados,
    IReadOnlyDictionary<string, string> Grupos, IReadOnlyDictionary<string, string> Fases, string[] Retirados)
{
    public static VinculosDosFormularios De(FormulariosDasRespostas formularios) =>
        new(formularios.Dados, formularios.Grupos, formularios.FasesDosFormularios, [.. formularios.Retirados]);
}
