namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>O registro de um formulário preenchido para uma convocação: como nasce e o que copia da chamada.</summary>
internal static class RegistroDoPreenchimentoDaConvocacao
{
    public static PreenchimentoDoFormularioRecord Novo(
        Guid inscricaoId, Guid convocacaoId, string formularioCodigo, DateTimeOffset agora) => new()
        {
            Id = Guid.CreateVersion7(),
            InscricaoId = inscricaoId,
            FormularioCodigo = formularioCodigo,
            Motivo = MotivoDoPreenchimento.Formulario,
            ConvocacaoId = convocacaoId,
            Situacao = SituacaoDoPreenchimento.Rascunho,
            CreatedAt = agora,
        };

    public static void Registrar(
        UniPlusDbContext contexto, PreenchimentoDoFormularioRecord registro, ConvocacaoDoPreenchimento convocacao, DateTimeOffset agora)
    {
        if (contexto.Entry(registro).State == EntityState.Detached)
        {
            contexto.PreenchimentosDoFormulario.Add(registro);
        }

        registro.FaseChave = convocacao.FaseChave;
        registro.VersaoConfiguracaoId = convocacao.VersaoConfiguracaoId;
        registro.ModalidadeCodigo = convocacao.Modalidade.Codigo;
        registro.ModalidadeNome = convocacao.Modalidade.Nome;
        registro.UpdatedAt = agora;
    }

    /// <summary>Marca o primeiro envio; o novo envio conserva quando e por quem o formulário foi enviado.</summary>
    public static void MarcarEnviado(PreenchimentoDoFormularioRecord registro, PreenchimentoDaConvocacao preenchimento)
    {
        if (registro.Situacao == SituacaoDoPreenchimento.Rascunho)
        {
            registro.Situacao = SituacaoDoPreenchimento.Enviado;
            registro.EnviadoEm = preenchimento.EnviadoEm;
            registro.EnviadoPor = preenchimento.ContaId;
        }
    }
}
