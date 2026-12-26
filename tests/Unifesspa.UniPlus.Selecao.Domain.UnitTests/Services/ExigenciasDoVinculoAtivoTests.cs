namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Quais formulários da convocação dependem da consulta do vínculo ativo de graduação.</summary>
public sealed class ExigenciasDoVinculoAtivoTests
{
    private static readonly CodigoDoFormulario Inscricao = FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao);
    private static readonly CodigoDoFormulario Habilitacao = FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao);

    [Fact(DisplayName = "Só o formulário com exigência que cita o vínculo depende da consulta")]
    public void FormularioComExigenciaPeloVinculo_EOUnicoDevolvido() =>
        ExigenciasDoVinculoAtivo.FormulariosQueCitam(
            [Exigencia(PapelDoFormularioDeTeste.Inscricao, "BAIXA_RENDA"), Exigencia(PapelDoFormularioDeTeste.Habilitacao, ExigenciasDoVinculoAtivo.CodigoDoDado)],
            [Inscricao, Habilitacao]).Should().Equal(Habilitacao);

    [Fact(DisplayName = "O vínculo citado junto de outro dado também conta, e o formulário não se repete")]
    public void VinculoEntreOutrosDados_ContaUmaVez() =>
        ExigenciasDoVinculoAtivo.FormulariosQueCitam(
            [
                Exigencia(PapelDoFormularioDeTeste.Habilitacao, "BAIXA_RENDA", ExigenciasDoVinculoAtivo.CodigoDoDado),
                Exigencia(PapelDoFormularioDeTeste.Habilitacao, ExigenciasDoVinculoAtivo.CodigoDoDado),
            ],
            [Habilitacao]).Should().Equal(Habilitacao);

    [Fact(DisplayName = "A exigência pelo vínculo em formulário que a convocação não pede não gera consulta")]
    public void FormularioForaDaConvocacao_NaoConta() =>
        ExigenciasDoVinculoAtivo.FormulariosQueCitam(
            [Exigencia(PapelDoFormularioDeTeste.Habilitacao, ExigenciasDoVinculoAtivo.CodigoDoDado)], [Inscricao]).Should().BeEmpty();

    [Fact(DisplayName = "Sem exigência que cite o vínculo, nenhum formulário depende da consulta")]
    public void SemCitacao_NenhumFormulario() =>
        ExigenciasDoVinculoAtivo.FormulariosQueCitam(
            [Exigencia(PapelDoFormularioDeTeste.Habilitacao), Exigencia(PapelDoFormularioDeTeste.Habilitacao, "BAIXA_RENDA")], [Habilitacao])
            .Should().BeEmpty();

    [Fact(DisplayName = "A exigência sem vínculo recebe os demais dados e a outra recebe todos")]
    public void DadosDaExigencia_SemVinculo_RemoveSomenteOVinculo()
    {
        Guid semVinculo = Guid.NewGuid();
        HashSet<Guid> exigenciasSemVinculo = [semVinculo];
        DadoResolvido outroDado = DadoResolvido.NaoInformado();
        Dictionary<string, DadoResolvido> dados = new(StringComparer.Ordinal)
        {
            [ExigenciasDoVinculoAtivo.CodigoDoDado] = DadoResolvido.Indeterminado(),
            ["OUTRO_DADO"] = outroDado,
        };
        ExigenciasDoVinculoAtivo.DadosDaExigencia(semVinculo, dados, exigenciasSemVinculo)
            .Should().ContainSingle().Which.Should().Be(new KeyValuePair<string, DadoResolvido>("OUTRO_DADO", outroDado));
        ExigenciasDoVinculoAtivo.DadosDaExigencia(Guid.NewGuid(), dados, exigenciasSemVinculo).Should().BeSameAs(dados);
    }

    private static DocumentoExigido Exigencia(PapelDoFormularioDeTeste formulario, params string[] dados) =>
        new DocumentoExigidoBuilder()
            .NaFase(Guid.CreateVersion7(), formulario)
            .ComAplicabilidade(dados.Length == 0
                ? new AplicabilidadeDaExigencia(Aplicabilidade.Geral, [])
                : new AplicabilidadeDaExigencia(Aplicabilidade.Condicional,
                    [.. dados.Select(static d => CondicaoGatilho.Criar(0, d, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]))
            .Construir();
}
