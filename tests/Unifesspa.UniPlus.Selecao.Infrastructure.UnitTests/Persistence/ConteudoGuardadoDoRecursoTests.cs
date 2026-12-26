namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

/// <summary>Os documentos da versão do recurso são guardados com as respostas, no mesmo conteúdo cifrado.</summary>
public sealed class ConteudoGuardadoDoRecursoTests : IDisposable
{
    private const string Numero = "000001";
    private static readonly DateTimeOffset PublicadoEm = new(2027, 1, 25, 14, 0, 0, TimeSpan.FromHours(-3));

    private static readonly DocumentoNoRecurso[] Documentos =
    [
        new(Guid.CreateVersion7(), Guid.CreateVersion7(), OcorrenciaId: null, "Laudo", HashSha256: null),
        new(Guid.CreateVersion7(), Guid.CreateVersion7(), OcorrenciaId: "membro-1", "Documento complementar", new string('a', 64)),
    ];

    private readonly ServiceProvider _provedor = new ServiceCollection().AddLogging()
        .AddUniPlusEncryption(configure: static opcoes => opcoes.LocalKey = Convert.ToBase64String(new byte[32])).BuildServiceProvider();

    public void Dispose() => _provedor.Dispose();

    [Fact(DisplayName = "Os documentos voltam como foram enviados, com e sem SHA-256, e não ficam em claro")]
    public async Task Restaurar_DevolveOsDocumentos()
    {
        RecursoApresentado recurso = Recurso(Documentos);
        VersaoDoRecurso versao = recurso.VersaoAtual;
        ConteudoGuardadoDoRecurso guardado = new(
            _provedor.GetRequiredService<IUniPlusEncryptionService>(), _provedor.GetRequiredService<IUniPlusBlindIndexService>());

        await guardado.GuardarAsync(versao, CancellationToken.None);
        versao.Restaurar(ConteudoDoRecurso.Criar(new Dictionary<string, JsonElement>(), new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []));
        await guardado.RestaurarAsync(versao, CancellationToken.None);

        versao.Conteudo.Documentos.Should().Equal(Documentos);
        recurso.IntegridadeConfere(versao, Numero).Should().BeTrue();
        Encoding.UTF8.GetString(versao.ConteudoCifrado).Should().NotContain(Documentos[0].ArquivoId.ToString());
    }

    private static RecursoApresentado Recurso(DocumentoNoRecurso[] documentos)
    {
        AtoDoProcesso ato = AtoDoProcesso.Registrar(
            new NovoAtoDoProcesso(
                Guid.CreateVersion7(), Guid.CreateVersion7(), "RESULTADO", "Resultado", "5/2027", new DateOnly(2027, 1, 25), "Responsável", "ceps",
                "processo", Guid.CreateVersion7(), [], AtoCorrigidoId: null, MotivoDaCorrecao: null),
            PublicadoEm).Value!;
        PrazoDeRecurso prazo = PrazoDeRecurso.Abrir(ato, Guid.CreateVersion7(), new(PublicadoEm, PublicadoEm, PublicadoEm.AddDays(2)));
        DecisaoContestada decisao = DecisaoContestada.Criar(
            LugarDaDecisao.DaFase(Guid.CreateVersion7()), TipoMotivoDeDecisao.Classificacao, alvo: null, chamadaId: null);
        ConteudoDoRecurso conteudo = ConteudoDoRecurso.Criar(
            new Dictionary<string, JsonElement> { ["JUSTIFICATIVA"] = JsonSerializer.SerializeToElement("Texto") },
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []).ComDocumentos(documentos);

        return RecursoApresentado.Criar(prazo, new(Guid.CreateVersion7(), Numero, Guid.CreateVersion7()), new([decisao], conteudo), PublicadoEm);
    }
}
