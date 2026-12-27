using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <summary>Adds the record of sign-ins over the identity provider and gives an untouched "Your Service is Ready" email the account's details.</summary>
    public partial class AddSignOnRecordsAndServiceReadyTemplate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SignOnRecords",
                columns: table => new
                {
                    Subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    LastSignedInAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SignOnRecords", x => x.Subject);
                });

            migrationBuilder.Sql(
                """
                UPDATE "EmailTemplates" SET "Body" = '<p>Your service <strong>{{ service.product_name }}</strong> is ready.</p><ul>{% if service.domain %}<li>Domain: {{ service.domain }}</li>{% endif %}{% if service.username %}<li>Username: {{ service.username }}</li>{% endif %}{% if service.panel_url %}<li>Control panel: <a href="{{ service.panel_url }}">{{ service.panel_url }}</a></li>{% endif %}{% if service.server_ip %}<li>Server IP address: {{ service.server_ip }}</li>{% endif %}{% if service.nameservers %}<li>Nameservers: {{ service.nameservers }}</li>{% endif %}</ul><p>For your security, the password is not sent by email. Sign in from your service page: <a href="{{ service.url }}">{{ service.url }}</a></p>'
                WHERE "Slug" = 'service-provisioned' AND "Language" = 'en' AND "Body" = '<p>Your hosting service has been provisioned.</p>';
                UPDATE "EmailTemplates" SET "Body" = '<p>Ваша услуга <strong>{{ service.product_name }}</strong> готова.</p><ul>{% if service.domain %}<li>Домен: {{ service.domain }}</li>{% endif %}{% if service.username %}<li>Имя пользователя: {{ service.username }}</li>{% endif %}{% if service.panel_url %}<li>Панель управления: <a href="{{ service.panel_url }}">{{ service.panel_url }}</a></li>{% endif %}{% if service.server_ip %}<li>IP-адрес сервера: {{ service.server_ip }}</li>{% endif %}{% if service.nameservers %}<li>Серверы имён: {{ service.nameservers }}</li>{% endif %}</ul><p>В целях безопасности пароль не отправляется по почте. Войдите со страницы услуги: <a href="{{ service.url }}">{{ service.url }}</a></p>'
                WHERE "Slug" = 'service-provisioned' AND "Language" = 'ru' AND "Body" = '<p>Ваша услуга хостинга подключена.</p>';
                UPDATE "EmailTemplates" SET "Body" = '<p>Ձեր <strong>{{ service.product_name }}</strong> ծառայությունը պատրաստ է։</p><ul>{% if service.domain %}<li>Դոմեն: {{ service.domain }}</li>{% endif %}{% if service.username %}<li>Օգտանուն: {{ service.username }}</li>{% endif %}{% if service.panel_url %}<li>Կառավարման վահանակ: <a href="{{ service.panel_url }}">{{ service.panel_url }}</a></li>{% endif %}{% if service.server_ip %}<li>Սերվերի IP հասցե: {{ service.server_ip }}</li>{% endif %}{% if service.nameservers %}<li>Անվանասերվերներ: {{ service.nameservers }}</li>{% endif %}</ul><p>Անվտանգության համար գաղտնաբառը էլ. փոստով չի ուղարկվում։ Մուտք գործեք ծառայության էջից՝ <a href="{{ service.url }}">{{ service.url }}</a></p>'
                WHERE "Slug" = 'service-provisioned' AND "Language" = 'hy' AND "Body" = '<p>Ձեր հոսթինգ ծառայությունը միացված է։</p>';
                UPDATE "EmailTemplates" SET "Body" = '<p>Ihr Dienst <strong>{{ service.product_name }}</strong> ist bereit.</p><ul>{% if service.domain %}<li>Domain: {{ service.domain }}</li>{% endif %}{% if service.username %}<li>Benutzername: {{ service.username }}</li>{% endif %}{% if service.panel_url %}<li>Verwaltungsoberfläche: <a href="{{ service.panel_url }}">{{ service.panel_url }}</a></li>{% endif %}{% if service.server_ip %}<li>IP-Adresse des Servers: {{ service.server_ip }}</li>{% endif %}{% if service.nameservers %}<li>Nameserver: {{ service.nameservers }}</li>{% endif %}</ul><p>Aus Sicherheitsgründen wird das Passwort nicht per E-Mail gesendet. Melden Sie sich über die Seite Ihres Dienstes an: <a href="{{ service.url }}">{{ service.url }}</a></p>'
                WHERE "Slug" = 'service-provisioned' AND "Language" = 'de' AND "Body" = '<p>Ihr Hosting-Dienst wurde eingerichtet.</p>';
                UPDATE "EmailTemplates" SET "Body" = '<p>Su servicio <strong>{{ service.product_name }}</strong> está listo.</p><ul>{% if service.domain %}<li>Dominio: {{ service.domain }}</li>{% endif %}{% if service.username %}<li>Nombre de usuario: {{ service.username }}</li>{% endif %}{% if service.panel_url %}<li>Panel de control: <a href="{{ service.panel_url }}">{{ service.panel_url }}</a></li>{% endif %}{% if service.server_ip %}<li>Dirección IP del servidor: {{ service.server_ip }}</li>{% endif %}{% if service.nameservers %}<li>Servidores de nombres: {{ service.nameservers }}</li>{% endif %}</ul><p>Por su seguridad, la contraseña no se envía por correo. Inicie sesión desde la página de su servicio: <a href="{{ service.url }}">{{ service.url }}</a></p>'
                WHERE "Slug" = 'service-provisioned' AND "Language" = 'es' AND "Body" = '<p>Su servicio de hosting ha sido activado.</p>';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SignOnRecords");

            migrationBuilder.Sql(
                """
                UPDATE "EmailTemplates" SET "Body" = '<p>Your hosting service has been provisioned.</p>'
                WHERE "Slug" = 'service-provisioned' AND "Language" = 'en' AND "Body" = '<p>Your service <strong>{{ service.product_name }}</strong> is ready.</p><ul>{% if service.domain %}<li>Domain: {{ service.domain }}</li>{% endif %}{% if service.username %}<li>Username: {{ service.username }}</li>{% endif %}{% if service.panel_url %}<li>Control panel: <a href="{{ service.panel_url }}">{{ service.panel_url }}</a></li>{% endif %}{% if service.server_ip %}<li>Server IP address: {{ service.server_ip }}</li>{% endif %}{% if service.nameservers %}<li>Nameservers: {{ service.nameservers }}</li>{% endif %}</ul><p>For your security, the password is not sent by email. Sign in from your service page: <a href="{{ service.url }}">{{ service.url }}</a></p>';
                UPDATE "EmailTemplates" SET "Body" = '<p>Ваша услуга хостинга подключена.</p>'
                WHERE "Slug" = 'service-provisioned' AND "Language" = 'ru' AND "Body" = '<p>Ваша услуга <strong>{{ service.product_name }}</strong> готова.</p><ul>{% if service.domain %}<li>Домен: {{ service.domain }}</li>{% endif %}{% if service.username %}<li>Имя пользователя: {{ service.username }}</li>{% endif %}{% if service.panel_url %}<li>Панель управления: <a href="{{ service.panel_url }}">{{ service.panel_url }}</a></li>{% endif %}{% if service.server_ip %}<li>IP-адрес сервера: {{ service.server_ip }}</li>{% endif %}{% if service.nameservers %}<li>Серверы имён: {{ service.nameservers }}</li>{% endif %}</ul><p>В целях безопасности пароль не отправляется по почте. Войдите со страницы услуги: <a href="{{ service.url }}">{{ service.url }}</a></p>';
                UPDATE "EmailTemplates" SET "Body" = '<p>Ձեր հոսթինգ ծառայությունը միացված է։</p>'
                WHERE "Slug" = 'service-provisioned' AND "Language" = 'hy' AND "Body" = '<p>Ձեր <strong>{{ service.product_name }}</strong> ծառայությունը պատրաստ է։</p><ul>{% if service.domain %}<li>Դոմեն: {{ service.domain }}</li>{% endif %}{% if service.username %}<li>Օգտանուն: {{ service.username }}</li>{% endif %}{% if service.panel_url %}<li>Կառավարման վահանակ: <a href="{{ service.panel_url }}">{{ service.panel_url }}</a></li>{% endif %}{% if service.server_ip %}<li>Սերվերի IP հասցե: {{ service.server_ip }}</li>{% endif %}{% if service.nameservers %}<li>Անվանասերվերներ: {{ service.nameservers }}</li>{% endif %}</ul><p>Անվտանգության համար գաղտնաբառը էլ. փոստով չի ուղարկվում։ Մուտք գործեք ծառայության էջից՝ <a href="{{ service.url }}">{{ service.url }}</a></p>';
                UPDATE "EmailTemplates" SET "Body" = '<p>Ihr Hosting-Dienst wurde eingerichtet.</p>'
                WHERE "Slug" = 'service-provisioned' AND "Language" = 'de' AND "Body" = '<p>Ihr Dienst <strong>{{ service.product_name }}</strong> ist bereit.</p><ul>{% if service.domain %}<li>Domain: {{ service.domain }}</li>{% endif %}{% if service.username %}<li>Benutzername: {{ service.username }}</li>{% endif %}{% if service.panel_url %}<li>Verwaltungsoberfläche: <a href="{{ service.panel_url }}">{{ service.panel_url }}</a></li>{% endif %}{% if service.server_ip %}<li>IP-Adresse des Servers: {{ service.server_ip }}</li>{% endif %}{% if service.nameservers %}<li>Nameserver: {{ service.nameservers }}</li>{% endif %}</ul><p>Aus Sicherheitsgründen wird das Passwort nicht per E-Mail gesendet. Melden Sie sich über die Seite Ihres Dienstes an: <a href="{{ service.url }}">{{ service.url }}</a></p>';
                UPDATE "EmailTemplates" SET "Body" = '<p>Su servicio de hosting ha sido activado.</p>'
                WHERE "Slug" = 'service-provisioned' AND "Language" = 'es' AND "Body" = '<p>Su servicio <strong>{{ service.product_name }}</strong> está listo.</p><ul>{% if service.domain %}<li>Dominio: {{ service.domain }}</li>{% endif %}{% if service.username %}<li>Nombre de usuario: {{ service.username }}</li>{% endif %}{% if service.panel_url %}<li>Panel de control: <a href="{{ service.panel_url }}">{{ service.panel_url }}</a></li>{% endif %}{% if service.server_ip %}<li>Dirección IP del servidor: {{ service.server_ip }}</li>{% endif %}{% if service.nameservers %}<li>Servidores de nombres: {{ service.nameservers }}</li>{% endif %}</ul><p>Por su seguridad, la contraseña no se envía por correo. Inicie sesión desde la página de su servicio: <a href="{{ service.url }}">{{ service.url }}</a></p>';
                """);
        }
    }
}
