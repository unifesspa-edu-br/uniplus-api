namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Chamadas;

using System.Text.Json;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>As inscrições que o cenário grava, com o nome e o CPF cifrados.</summary>
internal sealed partial class CenarioDaPublicacaoDeChamada
{
    private static readonly Dictionary<string, DefinicaoDaResposta> Definicoes = new(StringComparer.Ordinal)
    {
        ["CPF"] = new(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: true),
        ["NOME"] = new(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: true),
        ["NOME_SOCIAL"] = new(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: true),
        ["DESEJA_NOME_SOCIAL"] = new(TipoDoValorDeResposta.SimOuNao, Multivalorado: false, Identificador: false),
    };

    // A Fernanda prefere o nome social.
    private static Dictionary<string, JsonElement> RespostasDaFernanda() => new(StringComparer.Ordinal)
    {
        ["NOME"] = JsonSerializer.SerializeToElement(PersonasDeTeste.NomeFernandaDrumond),
        ["NOME_SOCIAL"] = JsonSerializer.SerializeToElement(PersonasDeTeste.NomeSocialFernandaDrumond),
        ["DESEJA_NOME_SOCIAL"] = JsonSerializer.SerializeToElement(true),
    };

    private static Dictionary<string, JsonElement> RespostasDoKevin() => new(StringComparer.Ordinal)
    {
        ["NOME"] = JsonSerializer.SerializeToElement(PersonasDeTeste.NomeKevinCarvalho),
    };

    private static EstadoDaInscricao Enviada(string numero) =>
        EstadoDaInscricao.Reidratar(SituacaoInscricao.Enviada, numero, CancelamentoDaInscricao.Reidratar(null, null, null));

    private async Task<Guid> SemearInscricaoAsync(
        Cpf cpf, string conta, EstadoDaInscricao estado, Dictionary<string, JsonElement> nomes)
    {
        Guid versaoId = await VersaoVigenteAsync();
        Dictionary<string, JsonElement> respostas = new(nomes, StringComparer.Ordinal)
        {
            ["CPF"] = JsonSerializer.SerializeToElement(cpf.Valor),
        };
        Inscricao inscricao = Domain.Entities.Inscricao.Reidratar(
            Guid.CreateVersion7(), Publicado.ProcessoId,
            TitularDaInscricao.Reidratar(cpf, conta, TestAuthHandler.DefaultIssuer),
            estado, Formulario(versaoId, respostas), 1, new DatasDeGravacaoDaInscricao(default, null));
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<IInscricaoRepository>().AdicionarAsync(inscricao);
        await escopo.ServiceProvider.GetRequiredService<IUnitOfWork>().SalvarAlteracoesAsync();
        return inscricao.Id;
    }

    private FormularioDaInscricao Formulario(Guid versaoId, Dictionary<string, JsonElement> respostas) =>
        FormularioDaInscricao.Reidratar(
            versaoId,
            PreenchimentoDoCandidato.Criar(
                OpcoesDeCursoDaInscricao.Reidratar(_ofertaCursoId, null), respostas,
                new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(StringComparer.Ordinal), []),
            new Dictionary<string, JsonElement>(StringComparer.Ordinal),
            respostas.Keys.ToDictionary(static codigo => codigo, static codigo => Definicoes[codigo], StringComparer.Ordinal),
            FormulariosDoProcessoDeTeste.Produtores(respostas.Keys, []));
}
