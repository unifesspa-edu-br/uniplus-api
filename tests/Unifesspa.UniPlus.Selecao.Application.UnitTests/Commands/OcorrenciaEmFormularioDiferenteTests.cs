namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class OcorrenciaEmFormularioDiferenteTests
{
    private const string FormularioDoGrupo = "FORMULARIO_A";
    private const string FormularioDoDocumento = "FORMULARIO_B";
    private const string Grupo = "DEPENDENTES";
    private const string Ocorrencia = "membro-1";

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    public async Task RecusaDaOcorrencia_FormulariosComEnviosDiferentes_UsaInscricaoAdequada(bool documentoEnviado, bool ocorrenciaOriginal, bool permitida)
    {
        CenarioDosDocumentosDaInscricaoDeTeste cenario = new();
        Inscricao inscricao = InscricaoOriginal(cenario, ocorrenciaOriginal);
        CorrecoesDaInscricao correcoes = Correcoes(inscricao, documentoEnviado);
        PermissaoParaAlterarArquivos permissao = await cenario.ResolverPermissao().ResolverAsync(inscricao, correcoes, DivulgacaoDeTeste.DentroDoPeriodo, CancellationToken.None);
        DomainError? recusa = permissao.RecusaDaOcorrencia(FormularioDoDocumento, Grupo, Ocorrencia);
        if (permitida) recusa.Should().BeNull();
        else recusa!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.OcorrenciaInvalida);
    }

    [Theory]
    [InlineData(null, Grupo)]
    [InlineData(" ", Grupo)]
    [InlineData(Ocorrencia, "GRUPO_INEXISTENTE")]
    public async Task RecusaDaOcorrencia_CorrecaoComChaveOuGrupoInvalido_Recusa(string? ocorrencia, string grupo)
    {
        CenarioDosDocumentosDaInscricaoDeTeste cenario = new();
        Inscricao inscricao = InscricaoOriginal(cenario, false);
        PermissaoParaAlterarArquivos permissao = await cenario.ResolverPermissao().ResolverAsync(
            inscricao, Correcoes(inscricao, true), DivulgacaoDeTeste.DentroDoPeriodo, CancellationToken.None);
        permissao.RecusaDaOcorrencia(FormularioDoDocumento, grupo, ocorrencia)!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.OcorrenciaInvalida);
    }

    private static Inscricao InscricaoOriginal(CenarioDosDocumentosDaInscricaoDeTeste cenario, bool comOcorrencia)
    {
        Inscricao inscricao = cenario.ComFormularioEnviado();
        FormularioDaInscricao formulario = ComOcorrencia(inscricao.Formulario, comOcorrencia);
        return Inscricao.Reidratar(inscricao.Id, inscricao.ProcessoSeletivoId, inscricao.Titular, inscricao.Estado,
            formulario, inscricao.Revisao, new DatasDeGravacaoDaInscricao(default, null));
    }

    private static CorrecoesDaInscricao Correcoes(Inscricao inscricao, bool documentoEnviado)
    {
        Dictionary<string, Guid> preenchimentos = new() { [FormularioDoGrupo] = Guid.NewGuid() };
        if (documentoEnviado) preenchimentos.Add(FormularioDoDocumento, Guid.NewGuid());
        CorrecoesDaInscricao correcoes = new(inscricao.Id, preenchimentos, []);
        return correcoes;
    }

    private static FormularioDaInscricao ComOcorrencia(FormularioDaInscricao formulario, bool presente)
    {
        OcorrenciaDeGrupoInscricao[] ocorrencias = presente ? [new(Ocorrencia, new Dictionary<string, JsonElement>())] : [];
        FormulariosDasRespostas formularios = new([], [new(Grupo, FormularioDoGrupo)], [new(FormularioDoGrupo, "INSCRICAO")]);
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(formulario.Preenchimento.Opcoes,
            formulario.Preenchimento.Respostas, new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> { [Grupo] = ocorrencias }, []);
        return FormularioDaInscricao.Reidratar(formulario.VersaoFormularioId, preenchimento, new Dictionary<string, JsonElement>(),
            new Dictionary<string, DefinicaoDaResposta>(), formularios);
    }
}
